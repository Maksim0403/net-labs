namespace Auth.Api.Models;

public record RegisterRequest(string UserName, string Email, string Password, string? FirstName = null, string? LastName = null);

public record LoginRequest(string? UserName, string? Email, string Password);

public record RefreshTokenRequest(string? RefreshToken);

public record RevokeTokenRequest(string? Token);

public record VerifyEmailRequest(string UserId, string Token);

public record ResendVerificationRequest(string Email);

public record ForgotPasswordRequest(string Email);

public record ResetPasswordRequest(string Email, string Token, string NewPassword);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public record AssignRoleRequest(string Role);

public record UpdateUserRequest(string? FirstName, string? LastName, string? PhoneNumber);

public record AuthResponse(string AccessToken, int ExpiresIn = 900, string TokenType = "Bearer");

public record UserDto(string Id, string UserName, string Email, bool EmailConfirmed, string? FirstName, string? LastName, IList<string> Roles);

public record RefreshTokenDto(int Id, string Token, DateTime CreatedAt, DateTime ExpiresAt, DateTime? RevokedAt, string? ReplacedByToken, bool IsActive);

