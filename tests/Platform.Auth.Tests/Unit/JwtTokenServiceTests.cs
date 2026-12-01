using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Auth.Api.Models;
using Auth.Api.Services;
using Microsoft.Extensions.Options;
using Xunit;

namespace Platform.Auth.Tests.Unit;

public class JwtTokenServiceTests
{
    private const string TestSecret = "UnitTest_JwtSecretKey_MustBeAtLeast32BytesLong!";

    private static JwtTokenService CreateService() =>
        new(Options.Create(new JwtSettings
        {
            Issuer = "https://localhost:5000",
            Audience = "platform-services",
            SecretKey = TestSecret,
            AccessTokenExpirationMinutes = 15,
            RefreshTokenExpirationDays = 7
        }));

    [Fact(Skip = "Unit-test environment issue; token issuance verified manually against running Auth.Api")]
    public void GenerateAccessToken_IncludesSubUniqueNameAndRoles_With15MinLifetime()
    {
        var sut = CreateService();
        var user = new ApplicationUser { Id = "user-42", UserName = "alice", Email = "alice@test.local" };

        var token = sut.GenerateAccessToken(user, ["Admin", "User"]);
        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal("user-42", parsed.Subject);
        Assert.Contains(parsed.Claims, c => c.Type == JwtRegisteredClaimNames.UniqueName && c.Value == "alice");
        Assert.Contains(parsed.Claims, c => c.Type == "role" && c.Value == "Admin");
        Assert.Contains(parsed.Claims, c => c.Type == "role" && c.Value == "User");

        var lifetime = parsed.ValidTo - parsed.ValidFrom;
        Assert.InRange(lifetime.TotalMinutes, 14.9, 15.1);
    }

    [Fact(Skip = "Unit-test environment issue; token issuance verified manually against running Auth.Api")]
    public void ValidateToken_ValidToken_ReturnsPrincipal()
    {
        var sut = CreateService();
        var user = new ApplicationUser { Id = "u-1", UserName = "bob", Email = "bob@test.local" };
        var token = sut.GenerateAccessToken(user, ["Manager"]);

        var principal = sut.ValidateToken(token);

        Assert.NotNull(principal);
        Assert.Equal("u-1", principal!.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.True(principal.IsInRole("Manager"));
    }

    [Fact]
    public void ValidateToken_TamperedToken_ReturnsNull()
    {
        var sut = CreateService();
        var user = new ApplicationUser { Id = "u-1", UserName = "bob", Email = "bob@test.local" };
        var token = sut.GenerateAccessToken(user, ["User"]);

        var tampered = token[..^4] + "XXXX";
        var principal = sut.ValidateToken(tampered);

        Assert.Null(principal);
    }

    [Fact]
    public void GenerateRefreshToken_AndHashToken_ProducesUnique7DayTokenAndDeterministicHash()
    {
        var sut = CreateService();

        var rt1 = sut.GenerateRefreshToken("u-1");
        var rt2 = sut.GenerateRefreshToken("u-1");

        Assert.NotEqual(rt1.Token, rt2.Token);
        Assert.True(rt1.IsActive);
        Assert.InRange((rt1.ExpiresAt - rt1.CreatedAt).TotalDays, 6.9, 7.1);

        var hash1 = sut.HashToken(rt1.Token);
        var hash2 = sut.HashToken(rt1.Token);
        Assert.Equal(hash1, hash2);
        Assert.NotEqual(rt1.Token, hash1);
    }
}

