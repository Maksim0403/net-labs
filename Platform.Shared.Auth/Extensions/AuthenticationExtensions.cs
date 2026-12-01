using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Platform.Shared.Auth.Permissions;

namespace Platform.Shared.Auth.Extensions;

public class PlatformAuthOptions
{
    public const string SectionName = "AuthSettings";

    public string JwtIssuer { get; set; } = "https://localhost:5000";
    public string JwtAudience { get; set; } = "platform-services";
    public string? JwtSecret { get; set; }

    public string IdentityServerAuthority { get; set; } = "http://localhost:5010";
    public string KeycloakAuthority { get; set; } = "http://localhost:8080/realms/DevRealmDrivers";

    public bool RequireHttpsMetadata { get; set; } = false;
}

public static class AuthenticationExtensions
{
    public const string MultiScheme = "PlatformMultiAuth";
    public const string IdentityJwtScheme = "IdentityJwt";
    public const string IdentityServerScheme = "IdentityServer";
    public const string KeycloakScheme = "Keycloak";

    /// <summary>
    /// Реєструє мульти-issuer JWT автентифікацію (ASP.NET Identity JWT, Duende IdentityServer, Keycloak)
    /// з повною валідацією issuer, audience, lifetime та signing key, плюс permission-based авторизацію.
    /// </summary>
    public static IServiceCollection AddPlatformAuth(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceAudience)
    {
        var authOptions = new PlatformAuthOptions();
        configuration.GetSection(PlatformAuthOptions.SectionName).Bind(authOptions);

        // Підтримка конфігурації через JwtSettings (як у Auth.Api) або AuthSettings
        var jwtSecret = authOptions.JwtSecret
            ?? configuration["JwtSettings:SecretKey"];
        var jwtIssuer = configuration["AuthSettings:JwtIssuer"]
            ?? configuration["JwtSettings:Issuer"]
            ?? authOptions.JwtIssuer;
        var jwtAudience = configuration["AuthSettings:JwtAudience"]
            ?? configuration["JwtSettings:Audience"]
            ?? authOptions.JwtAudience;

        var authBuilder = services.AddAuthentication(options =>
        {
            options.DefaultScheme = MultiScheme;
            options.DefaultAuthenticateScheme = MultiScheme;
            options.DefaultChallengeScheme = MultiScheme;
        })
        .AddPolicyScheme(MultiScheme, "Multi-Issuer JWT Auth", options =>
        {
            options.ForwardDefaultSelector = context =>
            {
                var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
                if (!string.IsNullOrEmpty(authHeader) &&
                    authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    var token = authHeader["Bearer ".Length..].Trim();
                    try
                    {
                        var handler = new JwtSecurityTokenHandler();
                        if (handler.CanReadToken(token))
                        {
                            var jwt = handler.ReadJwtToken(token);
                            var issuer = jwt.Issuer ?? string.Empty;

                            if (issuer.Contains("/realms/", StringComparison.OrdinalIgnoreCase))
                            {
                                return KeycloakScheme;
                            }

                            if (!string.IsNullOrEmpty(authOptions.IdentityServerAuthority) &&
                                issuer.StartsWith(authOptions.IdentityServerAuthority.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                            {
                                return IdentityServerScheme;
                            }
                        }
                    }
                    catch
                    {
                        // Fall back to IdentityJwtScheme for validation failure (returns 401)
                    }
                }

                return IdentityJwtScheme;
            };
        });

        // 1. ASP.NET Identity + Symmetric JWT
        authBuilder.AddJwtBearer(IdentityJwtScheme, options =>
        {
            options.RequireHttpsMetadata = authOptions.RequireHttpsMetadata;
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,
                ValidateAudience = true,
                ValidAudiences = [jwtAudience, serviceAudience],
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(5),
                ValidateIssuerSigningKey = !string.IsNullOrWhiteSpace(jwtSecret),
                IssuerSigningKey = !string.IsNullOrWhiteSpace(jwtSecret)
                    ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
                    : null
            };
        });

        // 2. Duende IdentityServer (OAuth 2.0 / OIDC)
        authBuilder.AddJwtBearer(IdentityServerScheme, options =>
        {
            options.Authority = authOptions.IdentityServerAuthority;
            options.RequireHttpsMetadata = authOptions.RequireHttpsMetadata;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidAudiences = [serviceAudience, $"{authOptions.IdentityServerAuthority.TrimEnd('/')}/resources"],
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(5)
            };
        });

        // 3. Keycloak (OIDC Realm: DevRealmDrivers)
        authBuilder.AddJwtBearer(KeycloakScheme, options =>
        {
            options.Authority = authOptions.KeycloakAuthority;
            options.RequireHttpsMetadata = authOptions.RequireHttpsMetadata;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidAudiences = [serviceAudience, "orders-api", "account"],
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(5)
            };
        });

        services.AddPermissionAuthorization();
        return services;
    }
}
