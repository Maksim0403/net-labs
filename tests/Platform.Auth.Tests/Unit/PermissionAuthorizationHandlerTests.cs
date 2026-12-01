using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Platform.Shared.Auth.Permissions;
using Xunit;

namespace Platform.Auth.Tests.Unit;

public class PermissionAuthorizationHandlerTests
{
    private static async Task<bool> EvaluateAsync(ClaimsPrincipal user, string requiredPermission)
    {
        var handler = new PermissionAuthorizationHandler();
        var requirement = new PermissionRequirement(requiredPermission);
        var context = new AuthorizationHandlerContext([requirement], user, null);
        await handler.HandleAsync(context);
        return context.HasSucceeded;
    }

    [Fact]
    public async Task KeycloakAuthorizationClaim_AllowsGrantedScope_DeniesMissingScope()
    {
        var authPayload = JsonSerializer.Serialize(new
        {
            permissions = new[]
            {
                new { rsname = "orders-api", scopes = new[] { "orders:read", "orders:update", "orders:approve" } }
            }
        });

        var identity = new ClaimsIdentity(
        [
            new Claim("sub", "john-1"),
            new Claim("authorization", authPayload)
        ], "Test");
        var user = new ClaimsPrincipal(identity);

        Assert.True(await EvaluateAsync(user, "orders:update"));
        Assert.True(await EvaluateAsync(user, "orders:approve"));
        Assert.False(await EvaluateAsync(user, "orders:delete"));
        Assert.False(await EvaluateAsync(user, "payments:read"));
    }

    [Fact]
    public async Task IdentityServerScopeClaim_MapsColonAndDotScopes()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim("sub", "svc-aggregator"),
            new Claim("scope", "orders.read products_api")
        ], "Test");
        var user = new ClaimsPrincipal(identity);

        Assert.True(await EvaluateAsync(user, "orders:read"));
        Assert.False(await EvaluateAsync(user, "orders:delete"));
        Assert.True(await EvaluateAsync(user, "products:read"));
        Assert.True(await EvaluateAsync(user, "products:publish"));
    }

    [Theory]
    [InlineData("Admin", "payments:refund", true)]
    [InlineData("Manager", "orders:update", true)]
    [InlineData("Manager", "orders:delete", false)]
    [InlineData("Manager", "payments:read", false)]
    [InlineData("User", "orders:create", true)]
    [InlineData("User", "orders:update", false)]
    [InlineData("Guest", "products:read", true)]
    [InlineData("Guest", "orders:read", false)]
    public async Task RoleMatrix_EnforcesExactPermissions(string role, string permission, bool expected)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Test");
        var user = new ClaimsPrincipal(identity);

        var actual = await EvaluateAsync(user, permission);
        Assert.Equal(expected, actual);
    }
}

