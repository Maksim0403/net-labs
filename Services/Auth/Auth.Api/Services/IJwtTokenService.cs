using System.Security.Claims;
using Auth.Api.Models;

namespace Auth.Api.Services;

public interface IJwtTokenService
{
    string GenerateAccessToken(ApplicationUser user, IEnumerable<string> roles);
    RefreshToken GenerateRefreshToken(string userId);
    string HashToken(string rawToken);
    ClaimsPrincipal? ValidateToken(string token);
}
