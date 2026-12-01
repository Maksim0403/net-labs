using System.Security.Claims;

namespace Platform.Shared.Auth.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static string? GetUserId(this ClaimsPrincipal principal)
    {
        return principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value 
            ?? principal?.FindFirst("sub")?.Value;
    }

    public static string? GetUsername(this ClaimsPrincipal principal)
    {
        return principal?.FindFirst(ClaimTypes.Name)?.Value
            ?? principal?.FindFirst("preferred_username")?.Value;
    }

    public static IEnumerable<string> GetRoles(this ClaimsPrincipal principal)
    {
        return (principal?.FindAll(ClaimTypes.Role) ?? Enumerable.Empty<Claim>())
            .Select(c => c.Value);
    }

    public static IEnumerable<string> GetScopes(this ClaimsPrincipal principal)
    {
        var scopesClaim = principal?.FindFirst("scope")?.Value;
        if (string.IsNullOrEmpty(scopesClaim))
            return Enumerable.Empty<string>();

        return scopesClaim.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    public static bool HasScope(this ClaimsPrincipal principal, string scope)
    {
        return principal.GetScopes().Contains(scope);
    }

    public static bool HasRole(this ClaimsPrincipal principal, string role)
    {
        return principal.GetRoles().Contains(role);
    }

    public static bool HasAnyRole(this ClaimsPrincipal principal, params string[] roles)
    {
        var userRoles = principal.GetRoles();
        return roles.Any(role => userRoles.Contains(role));
    }
}
