using System.Security.Claims;
using Auth.Api.Data;
using Auth.Api.Models;
using Auth.Api.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers;

[ApiController]
[Route("auth")]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ApplicationDbContext _dbContext;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IJwtTokenService jwtTokenService,
        ApplicationDbContext dbContext,
        IEmailSender emailSender,
        ILogger<AuthController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _jwtTokenService = jwtTokenService;
        _dbContext = dbContext;
        _emailSender = emailSender;
        _logger = logger;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, [FromServices] IValidator<RegisterRequest> validator)
    {
        var validation = await validator.ValidateAsync(request);
        if (!validation.IsValid)
        {
            foreach (var err in validation.Errors)
                ModelState.AddModelError(err.PropertyName, err.ErrorMessage);
            return ValidationProblem(ModelState);
        }

        if (await _userManager.FindByNameAsync(request.UserName) != null)
        {
            return BadRequest(new { Message = "Username is already taken." });
        }

        if (await _userManager.FindByEmailAsync(request.Email) != null)
        {
            return BadRequest(new { Message = "Email is already registered." });
        }

        var user = new ApplicationUser
        {
            UserName = request.UserName,
            Email = request.Email,
            FirstName = request.FirstName,
            LastName = request.LastName,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });
        }

        // Автоматично призначаємо роль User
        await _userManager.AddToRoleAsync(user, "User");

        // Генерація токена підтвердження email
        var emailToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        await _emailSender.SendEmailAsync(user.Email, "Підтвердження реєстрації",
            $"Ваш токен підтвердження: {emailToken}");

        _logger.LogInformation("User {UserName} successfully registered with role User.", user.UserName);

        return Ok(new
        {
            Message = "Користувача успішно зареєстровано. Підтвердьте email перед входом.",
            UserId = user.Id,
            EmailConfirmationToken = emailToken
        });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, [FromServices] IValidator<LoginRequest> validator)
    {
        var validation = await validator.ValidateAsync(request);
        if (!validation.IsValid)
        {
            foreach (var err in validation.Errors)
                ModelState.AddModelError(err.PropertyName, err.ErrorMessage);
            return ValidationProblem(ModelState);
        }

        ApplicationUser? user = null;
        if (!string.IsNullOrWhiteSpace(request.UserName))
        {
            user = await _userManager.FindByNameAsync(request.UserName);
        }
        if (user == null && !string.IsNullOrWhiteSpace(request.Email))
        {
            user = await _userManager.FindByEmailAsync(request.Email);
        }

        if (user == null)
        {
            return Unauthorized(new { Message = "Невірний логін або пароль." });
        }

        // Перевірка підтвердження email
        if (!user.EmailConfirmed)
        {
            return BadRequest(new { Message = "Email не підтверджено. Підтвердьте email перед входом." });
        }

        var checkPassword = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (checkPassword.IsLockedOut)
        {
            return StatusCode(423, new { Message = "Акаунт тимчасово заблоковано через перевищення спроб входу." });
        }
        if (!checkPassword.Succeeded)
        {
            return Unauthorized(new { Message = "Невірний логін або пароль." });
        }

        var roles = await _userManager.GetRolesAsync(user);
        var accessToken = _jwtTokenService.GenerateAccessToken(user, roles);
        var refreshToken = _jwtTokenService.GenerateRefreshToken(user.Id);
        var rawRefreshToken = refreshToken.Token;
        refreshToken.Token = _jwtTokenService.HashToken(rawRefreshToken);

        _dbContext.RefreshTokens.Add(refreshToken);
        await _dbContext.SaveChangesAsync();

        SetRefreshTokenCookie(rawRefreshToken, refreshToken.ExpiresAt);

        _logger.LogInformation("User {UserName} successfully logged in.", user.UserName);

        return Ok(new AuthResponse(accessToken, 900, "Bearer"));
    }

    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest? request)
    {
        var tokenString = Request.Cookies["refreshToken"] ?? request?.RefreshToken;
        if (string.IsNullOrWhiteSpace(tokenString))
        {
            return BadRequest(new { Message = "Refresh token не знайдено в cookie або тілі запиту." });
        }

        var tokenHash = _jwtTokenService.HashToken(tokenString);
        var existingToken = await _dbContext.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == tokenHash);

        if (existingToken == null || !existingToken.IsActive)
        {
            return Unauthorized(new { Message = "Недійсний або відкликаний refresh token." });
        }

        var user = existingToken.User;
        if (user == null)
        {
            return Unauthorized(new { Message = "Користувача не знайдено." });
        }

        // Ротація токенів: старий токен відкликається, новий створюється (збереження у вигляді SHA-256 хешу)
        var newToken = _jwtTokenService.GenerateRefreshToken(user.Id);
        var newRawToken = newToken.Token;
        newToken.Token = _jwtTokenService.HashToken(newRawToken);

        existingToken.RevokedAt = DateTime.UtcNow;
        existingToken.ReplacedByToken = newToken.Token;

        _dbContext.RefreshTokens.Add(newToken);
        await _dbContext.SaveChangesAsync();

        var roles = await _userManager.GetRolesAsync(user);
        var accessToken = _jwtTokenService.GenerateAccessToken(user, roles);

        SetRefreshTokenCookie(newRawToken, newToken.ExpiresAt);

        _logger.LogInformation("Refresh token rotated successfully for user {UserId}.", user.Id);

        return Ok(new AuthResponse(accessToken, 900, "Bearer"));
    }

    [HttpPost("revoke-token")]
    [Authorize]
    public async Task<IActionResult> RevokeToken([FromBody] RevokeTokenRequest? request)
    {
        var tokenString = request?.Token ?? Request.Cookies["refreshToken"];
        if (string.IsNullOrWhiteSpace(tokenString))
        {
            // Якщо токен не передано окремо, відкликаємо всі активні токени поточного користувача
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrEmpty(currentUserId))
            {
                var userTokens = await _dbContext.RefreshTokens
                    .Where(r => r.UserId == currentUserId && r.RevokedAt == null && r.ExpiresAt > DateTime.UtcNow)
                    .ToListAsync();

                foreach (var t in userTokens)
                {
                    t.RevokedAt = DateTime.UtcNow;
                }

                await _dbContext.SaveChangesAsync();
                Response.Cookies.Delete("refreshToken");
                return Ok(new { Message = "Усі активні refresh tokens користувача відкликано." });
            }

            return BadRequest(new { Message = "Токен для відкликання не вказано." });
        }

        var tokenHash = _jwtTokenService.HashToken(tokenString);
        var token = await _dbContext.RefreshTokens.FirstOrDefaultAsync(r => r.Token == tokenHash);
        if (token == null)
        {
            return NotFound(new { Message = "Токен не знайдено." });
        }

        if (token.IsActive)
        {
            token.RevokedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
        }

        Response.Cookies.Delete("refreshToken");
        return Ok(new { Message = "Токен успішно відкликано." });
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        var tokenString = Request.Cookies["refreshToken"];
        if (!string.IsNullOrEmpty(tokenString))
        {
            var tokenHash = _jwtTokenService.HashToken(tokenString);
        var token = await _dbContext.RefreshTokens.FirstOrDefaultAsync(r => r.Token == tokenHash);
            if (token != null && token.IsActive)
            {
                token.RevokedAt = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync();
            }
        }

        Response.Cookies.Delete("refreshToken");
        return Ok(new { Message = "Вихід виконано успішно, refresh token відкликано." });
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request)
    {
        var user = await _userManager.FindByIdAsync(request.UserId);
        if (user == null)
        {
            return NotFound(new { Message = "Користувача не знайдено." });
        }

        var result = await _userManager.ConfirmEmailAsync(user, request.Token);
        if (!result.Succeeded)
        {
            return BadRequest(new { Message = "Невірний або прострочений токен підтвердження email.", Errors = result.Errors.Select(e => e.Description) });
        }

        _logger.LogInformation("Email verified for user {UserId}.", user.Id);
        return Ok(new { Message = "Email успішно підтверджено." });
    }

    [HttpPost("resend-verification")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendVerification([FromBody] ResendVerificationRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null)
        {
            return Ok(new { Message = "Якщо email зареєстровано, лист надіслано повторно." });
        }

        if (user.EmailConfirmed)
        {
            return BadRequest(new { Message = "Email вже підтверджено." });
        }

        var emailToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        await _emailSender.SendEmailAsync(user.Email!, "Підтвердження реєстрації",
            $"Ваш новий токен підтвердження: {emailToken}");

        return Ok(new { Message = "Лист з новим токеном надіслано.", EmailConfirmationToken = emailToken });
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null)
        {
            return Ok(new { Message = "Якщо email зареєстровано, інструкції зі скидання пароля надіслано." });
        }

        var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
        await _emailSender.SendEmailAsync(user.Email!, "Скидання пароля",
            $"Ваш токен скидання пароля: {resetToken}");

        return Ok(new { Message = "Інструкції зі скидання пароля надіслано.", PasswordResetToken = resetToken });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null)
        {
            return BadRequest(new { Message = "Невірний запит скидання пароля." });
        }

        var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });
        }

        // Після скидання пароля — обов'язково відкликати всі refresh tokens!
        var userTokens = await _dbContext.RefreshTokens
            .Where(r => r.UserId == user.Id && r.RevokedAt == null)
            .ToListAsync();

        foreach (var t in userTokens)
        {
            t.RevokedAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Password reset and all refresh tokens revoked for user {UserId}.", user.Id);
        return Ok(new { Message = "Пароль успішно змінено. Будь ласка, увійдіть з новим паролем." });
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return NotFound(new { Message = "Користувача не знайдено." });
        }

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            return BadRequest(new { Errors = result.Errors.Select(e => e.Description) });
        }

        _logger.LogInformation("User {UserId} changed password successfully.", user.Id);
        return Ok(new { Message = "Пароль успішно змінено." });
    }

    private void SetRefreshTokenCookie(string token, DateTime expires)
    {
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Expires = expires,
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            Path = "/"
        };

        Response.Cookies.Append("refreshToken", token, cookieOptions);
    }
}

