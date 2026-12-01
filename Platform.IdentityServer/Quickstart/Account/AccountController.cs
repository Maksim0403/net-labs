using Duende.IdentityServer.Events;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Platform.IdentityServer.Models;

namespace Platform.IdentityServer.Quickstart.Account;

[SecurityHeaders]
[AllowAnonymous]
public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IIdentityServerInteractionService _interaction;
    private readonly IEventService _events;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IIdentityServerInteractionService interaction,
        IEventService events)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _interaction = interaction;
        _events = events;
    }

    [HttpGet]
    public async Task<IActionResult> Login(string returnUrl)
    {
        var vm = new LoginViewModel
        {
            ReturnUrl = returnUrl,
            EnableLocalLogin = true
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginInputModel model, string button)
    {
        var context = await _interaction.GetAuthorizationContextAsync(model.ReturnUrl);

        if (button != "login")
        {
            if (context != null)
            {
                await _interaction.DenyAuthorizationAsync(context, AuthorizationError.AccessDenied);
                if (context.IsNativeClient())
                {
                    return this.LoadingPage(model.ReturnUrl);
                }
                return Redirect(model.ReturnUrl);
            }
            return Redirect("~/");
        }

        if (ModelState.IsValid)
        {
            var user = await _userManager.FindByNameAsync(model.Username);
            if (user != null)
            {
                var result = await _signInManager.PasswordSignInAsync(user.UserName!, model.Password, model.RememberLogin, lockoutOnFailure: true);
                if (result.Succeeded)
                {
                    await _events.RaiseAsync(new UserLoginSuccessEvent(user.UserName, user.Id, user.UserName, clientId: context?.Client.ClientId));

                    if (context != null)
                    {
                        if (context.IsNativeClient())
                        {
                            return this.LoadingPage(model.ReturnUrl);
                        }
                        return Redirect(model.ReturnUrl);
                    }

                    if (Url.IsLocalUrl(model.ReturnUrl))
                    {
                        return Redirect(model.ReturnUrl);
                    }
                    if (string.IsNullOrEmpty(model.ReturnUrl))
                    {
                        return Redirect("~/");
                    }
                    throw new Exception("invalid return URL");
                }
            }

            await _events.RaiseAsync(new UserLoginFailureEvent(model.Username, "invalid credentials", clientId: context?.Client.ClientId));
            ModelState.AddModelError(string.Empty, "Невірне ім'я користувача або пароль");
        }

        var vm = new LoginViewModel
        {
            Username = model.Username,
            RememberLogin = model.RememberLogin,
            ReturnUrl = model.ReturnUrl
        };
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Logout(string logoutId)
    {
        var vm = new LogoutViewModel { LogoutId = logoutId, ShowLogoutPrompt = true };
        if (User?.Identity?.IsAuthenticated != true)
        {
            vm.ShowLogoutPrompt = false;
            return await Logout(vm);
        }

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(LogoutViewModel model)
    {
        var logout = await _interaction.GetLogoutContextAsync(model.LogoutId);

        var vm = new LoggedOutViewModel
        {
            AutomaticRedirectAfterSignOut = true,
            PostLogoutRedirectUri = logout?.PostLogoutRedirectUri ?? "~/",
            ClientName = string.IsNullOrEmpty(logout?.ClientName) ? logout?.ClientId ?? "" : logout.ClientName,
            SignOutIframeUrl = logout?.SignOutIFrameUrl ?? "",
            LogoutId = model.LogoutId
        };

        if (User?.Identity?.IsAuthenticated == true)
        {
            await _signInManager.SignOutAsync();
            await _events.RaiseAsync(new UserLogoutSuccessEvent(User.GetSubjectId(), User.GetDisplayName()));
        }

        return View("LoggedOut", vm);
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }
}

public static class AccountExtensions
{
    public static bool IsNativeClient(this AuthorizationRequest context)
    {
        return !context.RedirectUri.StartsWith("https", StringComparison.OrdinalIgnoreCase)
            && !context.RedirectUri.StartsWith("http", StringComparison.OrdinalIgnoreCase);
    }

    public static IActionResult LoadingPage(this Controller controller, string redirectUri)
    {
        controller.HttpContext.Response.StatusCode = 200;
        controller.HttpContext.Response.Headers["Location"] = "";
        return controller.View("Redirect", new { RedirectUri = redirectUri });
    }

    public static string GetSubjectId(this System.Security.Claims.ClaimsPrincipal principal)
    {
        return principal.FindFirst("sub")?.Value ?? string.Empty;
    }

    public static string GetDisplayName(this System.Security.Claims.ClaimsPrincipal principal)
    {
        return principal.FindFirst("name")?.Value ?? principal.FindFirst("sub")?.Value ?? string.Empty;
    }
}
