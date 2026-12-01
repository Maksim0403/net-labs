using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace Platform.Aggregator.Security;

/// <summary>
/// DelegatingHandler для отримання та кешування OAuth 2.0 Client Credentials токена
/// від Duende IdentityServer при міжсервісних викликах (Aggregator -> Orders/Products).
/// </summary>
public class ClientCredentialsTokenHandler(
    IHttpClientFactory httpClientFactory,
    IMemoryCache cache,
    IConfiguration configuration,
    ILogger<ClientCredentialsTokenHandler> logger) : DelegatingHandler
{
    private const string CacheKey = "aggregator_cc_access_token";

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Headers.Authorization is null)
        {
            var token = await GetAccessTokenAsync(cancellationToken);
            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }

        return await base.SendAsync(request, cancellationToken);
    }

    private async Task<string?> GetAccessTokenAsync(CancellationToken ct)
    {
        if (cache.TryGetValue(CacheKey, out string? cachedToken) && !string.IsNullOrEmpty(cachedToken))
        {
            return cachedToken;
        }

        var authority = configuration["IdentityServer:Authority"] ?? "http://identityserver";
        var clientId = configuration["IdentityServer:ClientId"] ?? "aggregator_service";
        var clientSecret = configuration["IdentityServer:ClientSecret"] ?? "aggregator_secret";
        var scope = configuration["IdentityServer:Scope"] ?? "orders_api products_api";

        try
        {
            var client = httpClientFactory.CreateClient("IdentityServerToken");
            var tokenEndpoint = $"{authority.TrimEnd('/')}/connect/token";

            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = clientSecret,
                ["scope"] = scope
            });

            var response = await client.PostAsync(tokenEndpoint, form, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Failed to acquire Client Credentials token from {Endpoint}. Status: {Status}",
                    tokenEndpoint, response.StatusCode);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var accessToken = doc.RootElement.GetProperty("access_token").GetString();
            var expiresIn = doc.RootElement.TryGetProperty("expires_in", out var expProp) ? expProp.GetInt32() : 3600;

            if (!string.IsNullOrEmpty(accessToken))
            {
                var ttl = TimeSpan.FromSeconds(Math.Max(30, expiresIn - 30));
                cache.Set(CacheKey, accessToken, ttl);
                logger.LogInformation("Acquired and cached Client Credentials token for {ClientId} (TTL: {Ttl}s).",
                    clientId, ttl.TotalSeconds);
            }

            return accessToken;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not acquire Client Credentials token from IdentityServer.");
            return null;
        }
    }
}

