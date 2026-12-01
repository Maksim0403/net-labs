using System.ComponentModel.DataAnnotations;

namespace Platform.IdentityServer.Quickstart.Account;

public class LoginInputModel
{
    [Required]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    public bool RememberLogin { get; set; }
    public string ReturnUrl { get; set; } = string.Empty;
}

public class LoginViewModel : LoginInputModel
{
    public bool AllowRememberLogin { get; set; } = true;
    public bool EnableLocalLogin { get; set; } = true;
}

public class LogoutViewModel
{
    public string LogoutId { get; set; } = string.Empty;
    public bool ShowLogoutPrompt { get; set; } = true;
}

public class LoggedOutViewModel
{
    public string PostLogoutRedirectUri { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string SignOutIframeUrl { get; set; } = string.Empty;
    public bool AutomaticRedirectAfterSignOut { get; set; }
    public string LogoutId { get; set; } = string.Empty;
}

