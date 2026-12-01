using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Auth.Api.Models;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Api.Services;

public class JwtTokenService : IJwtTokenService
{
    private readonly JwtSettings _settings;
    private readonly SymmetricSecurityKey _key;

    public JwtTokenService(IOptions<JwtSettings> settings)
    {
        _settings = settings.Value;
        if (string.IsNullOrWhiteSpace(_settings.SecretKey) || _settings.SecretKey.Length < 32)
        {
            throw new InvalidOperationException("JwtSettings:SecretKey must be configured and at least 32 characters long.");
        }

        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SecretKey));
    }

    public string GenerateAccessToken(ApplicationUser user, IEnumerable<string> roles)
    {
        var signingCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256);
        var handler = new JwtSecurityTokenHandler();
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(_settings.Issuer, _settings.Audience, [], now,
            now.AddMinutes(_settings.AccessTokenExpirationMinutes), signingCredentials);
        token.Payload[JwtRegisteredClaimNames.Sub] = user.Id;
        token.Payload[JwtRegisteredClaimNames.UniqueName] = user.UserName ?? string.Empty;
        token.Payload[JwtRegisteredClaimNames.Email] = user.Email ?? string.Empty;
        token.Payload[JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString();
        token.Payload["role"] = roles.ToArray();
        token.Payload["roles"] = roles.ToArray();
        return handler.WriteToken(token);
    }

    public RefreshToken GenerateRefreshToken(string userId)
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        var rawToken = Convert.ToBase64String(randomBytes);

        return new RefreshToken
        {
            Token = rawToken,
            UserId = userId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(_settings.RefreshTokenExpirationDays)
        };
    }

    public string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToBase64String(bytes);
    }

    public ClaimsPrincipal? ValidateToken(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = _key,
            ValidateIssuer = true,
            ValidIssuer = _settings.Issuer,
            ValidateAudience = true,
            ValidAudience = _settings.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        try
        {
            var principal = handler.ValidateToken(token, validationParameters, out var validatedToken);
            return validatedToken is JwtSecurityToken ? principal : null;
        }
        catch
        {
            return null;
        }
    }
}
