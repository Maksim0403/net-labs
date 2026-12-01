using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Platform.Shared.Auth.Policies;

namespace Platform.Shared.Auth.Permissions;

/// <summary>
/// Вимога наявності конкретного дозволу (permission / scope) у токені.
/// </summary>
public class PermissionRequirement : IAuthorizationRequirement
{
    public string Permission { get; }

    public PermissionRequirement(string permission)
    {
        Permission = permission ?? throw new ArgumentNullException(nameof(permission));
    }
}

/// <summary>
/// Атрибут для захисту ендпоінтів permission-based авторизацією: [RequirePermission("orders:read")].
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class RequirePermissionAttribute : AuthorizeAttribute
{
    public string Permission { get; }

    public RequirePermissionAttribute(string permission) : base(permission)
    {
        Permission = permission;
    }
}

/// <summary>
/// Обробник перевірки дозволів:
/// 1) Читає claim authorization.permissions (Keycloak Authorization Services).
/// 2) Читає scope / scp / permission claims (Duende IdentityServer).
/// 3) За відсутності authorization-claim перевіряє матрицю ролей (ASP.NET Identity JWT).
/// </summary>
public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return Task.CompletedTask;
        }

        // 1. Якщо у токені є Keycloak claim "authorization" з "permissions" — перевіряємо його строго
        var authClaim = context.User.FindFirst("authorization")?.Value;
        if (!string.IsNullOrEmpty(authClaim))
        {
            if (HasKeycloakPermission(authClaim, requirement.Permission))
            {
                context.Succeed(requirement);
                return Task.CompletedTask;
            }
            return Task.CompletedTask;
        }

        // 2. Перевірка прямого claim "permission"
        if (context.User.FindAll("permission")
            .Any(p => string.Equals(p.Value, requirement.Permission, StringComparison.OrdinalIgnoreCase)))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        // 3. Перевірка OAuth2 scopes ("scope" / "scp") — підтримка Duende IdentityServer (наприклад, orders.read / orders_api)
        var scopes = context.User.FindAll("scope")
            .Concat(context.User.FindAll("scp"))
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (scopes.Count > 0 && HasScopeMatch(scopes, requirement.Permission))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        // 4. Перевірка ролей за матрицею (ASP.NET Identity JWT або Keycloak realm_access без UMA-claim)
        var roles = GetUserRoles(context.User);
        foreach (var role in roles)
        {
            if (AuthorizationPolicies.RolePermissions.TryGetValue(role, out var allowed) &&
                allowed.Contains(requirement.Permission))
            {
                context.Succeed(requirement);
                return Task.CompletedTask;
            }
        }

        return Task.CompletedTask;
    }

    private static bool HasKeycloakPermission(string authClaimJson, string requiredPermission)
    {
        try
        {
            using var doc = JsonDocument.Parse(authClaimJson);
            if (!doc.RootElement.TryGetProperty("permissions", out var permissionsElement))
            {
                return false;
            }

            foreach (var perm in permissionsElement.EnumerateArray())
            {
                if (!perm.TryGetProperty("scopes", out var scopesElem))
                {
                    continue;
                }

                foreach (var scope in scopesElem.EnumerateArray())
                {
                    if (string.Equals(scope.GetString(), requiredPermission, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    private static bool HasScopeMatch(HashSet<string> scopes, string requiredPermission)
    {
        if (scopes.Contains(requiredPermission))
        {
            return true;
        }

        // Мапінг colon-нотації (orders:read) у dot-нотацію IdentityServer (orders.read / orders.write)
        var dotPermission = requiredPermission.Replace(':', '.');
        if (scopes.Contains(dotPermission))
        {
            return true;
        }

        var parts = requiredPermission.Split(':', 2);
        if (parts.Length == 2)
        {
            var domain = parts[0];
            var action = parts[1];

            if (scopes.Contains($"{domain}_api"))
            {
                return true;
            }

            if (action is "create" or "update" && scopes.Contains($"{domain}.write"))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> GetUserRoles(ClaimsPrincipal user)
    {
        var roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var claim in user.FindAll(ClaimTypes.Role).Concat(user.FindAll("roles")).Concat(user.FindAll("role")))
        {
            roles.Add(claim.Value);
        }

        var realmAccess = user.FindFirst("realm_access")?.Value;
        if (!string.IsNullOrEmpty(realmAccess))
        {
            try
            {
                using var doc = JsonDocument.Parse(realmAccess);
                if (doc.RootElement.TryGetProperty("roles", out var rolesElem))
                {
                    foreach (var r in rolesElem.EnumerateArray())
                    {
                        var val = r.GetString();
                        if (!string.IsNullOrEmpty(val))
                        {
                            roles.Add(val);
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed realm_access claim
            }
        }

        return roles;
    }
}

/// <summary>
/// Динамічний провайдер політик авторизації для підтримки [RequirePermission("...")].
/// </summary>
public class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallbackPolicyProvider;

    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    {
        _fallbackPolicyProvider = new DefaultAuthorizationPolicyProvider(options);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() =>
        _fallbackPolicyProvider.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() =>
        _fallbackPolicyProvider.GetFallbackPolicyAsync();

    public async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        var policy = await _fallbackPolicyProvider.GetPolicyAsync(policyName);
        if (policy != null)
        {
            return policy;
        }

        var builder = new AuthorizationPolicyBuilder();
        builder.AddRequirements(new PermissionRequirement(policyName));
        return builder.Build();
    }
}

public static class PermissionAuthorizationExtensions
{
    public static IServiceCollection AddPermissionAuthorization(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthorizationPolicies.AdminOnly, p => p.RequireRole("Admin", "admin"));
            options.AddPolicy(AuthorizationPolicies.ManagerOnly, p => p.RequireRole("Manager", "manager", "Admin", "admin"));

            // Scope-based політики для IdentityServer (Ч.2)
            options.AddPolicy("orders.read", p => p.AddRequirements(new PermissionRequirement(AuthorizationPolicies.OrdersRead)));
            options.AddPolicy("orders.write", p => p.AddRequirements(new PermissionRequirement(AuthorizationPolicies.OrdersUpdate)));
            options.AddPolicy("products.read", p => p.AddRequirements(new PermissionRequirement(AuthorizationPolicies.ProductsRead)));
            options.AddPolicy("products.write", p => p.AddRequirements(new PermissionRequirement(AuthorizationPolicies.ProductsUpdate)));
            options.AddPolicy("payments.read", p => p.AddRequirements(new PermissionRequirement(AuthorizationPolicies.PaymentsRead)));
            options.AddPolicy("payments.process", p => p.AddRequirements(new PermissionRequirement(AuthorizationPolicies.PaymentsProcess)));
        });

        return services;
    }
}

