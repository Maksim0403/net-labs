using Pulumi;
using Pulumi.Keycloak.OpenId;
using Pulumi.Keycloak.OpenId.Inputs;
namespace Keycloak.IaC;

public static class ClientFactoryExtensions
{
    /// <summary>
    /// Фабричний метод для створення клієнта Authorization Code Flow (Postman, Swagger тощо).
    /// </summary>
    public static Client CreateAuthorizationCodeClient(
        string name,
        Input<string> realmId,
        string clientId,
        InputList<string> redirectUris,
        string? clientSecret = null,
        bool requirePkce = false)
    {
        var clientArgs = new ClientArgs
        {
            RealmId = realmId,
            ClientId = clientId,
            Name = clientId,
            Enabled = true,
            AccessType = string.IsNullOrEmpty(clientSecret) ? "PUBLIC" : "CONFIDENTIAL",
            StandardFlowEnabled = true, // Authorization Code Flow
            DirectAccessGrantsEnabled = true,
            ServiceAccountsEnabled = false,
            ValidRedirectUris = redirectUris
        };

        if (requirePkce)
        {
            clientArgs.PkceCodeChallengeMethod = "S256";
        }

        if (!string.IsNullOrEmpty(clientSecret))
        {
            clientArgs.ClientSecret = clientSecret;
        }

        return new Client(name, clientArgs);
    }

    /// <summary>
    /// Фабричний метод для створення клієнта Client Credentials Flow (M2M / Service-to-Service, Aggregator).
    /// </summary>
    public static Client CreateClientCredentialsClient(
        string name,
        Input<string> realmId,
        string clientId,
        string clientSecret)
    {
        return new Client(name, new ClientArgs
        {
            RealmId = realmId,
            ClientId = clientId,
            Name = clientId,
            Enabled = true,
            AccessType = "CONFIDENTIAL",
            StandardFlowEnabled = false,
            DirectAccessGrantsEnabled = false,
            ServiceAccountsEnabled = true, // Client Credentials
            ClientSecret = clientSecret,
            Authorization = new ClientAuthorizationArgs
            {
                PolicyEnforcementMode = "ENFORCING"
            }
        });
    }

    /// <summary>
    /// Фабричний метод для створення Resource Server з Authorization Services.
    /// </summary>
    public static Client CreateResourceServer(
        string name,
        Input<string> realmId,
        string clientId,
        string clientSecret)
    {
        return new Client(name, new ClientArgs
        {
            RealmId = realmId,
            ClientId = clientId,
            Name = clientId,
            Enabled = true,
            AccessType = "CONFIDENTIAL",
            ServiceAccountsEnabled = true,
            ClientSecret = clientSecret,
            Authorization = new ClientAuthorizationArgs
            {
                PolicyEnforcementMode = "ENFORCING"
            }
        });
    }

    /// <summary>
    /// Extension-метод для додавання Audience Protocol Mapper до клієнта.
    /// </summary>
    public static AudienceProtocolMapper AddAudienceMapper(
        this Client client,
        string name,
        Input<string> realmId,
        string audience)
    {
        return new AudienceProtocolMapper(name, new AudienceProtocolMapperArgs
        {
            RealmId = realmId,
            ClientId = client.Id,
            Name = name,
            IncludedCustomAudience = audience,
            AddToIdToken = true,
            AddToAccessToken = true
        });
    }

    /// <summary>
    /// Extension-метод для прив'язки default client scopes.
    /// </summary>
    public static ClientDefaultScopes AddDefaultScopes(
        this Client client,
        string name,
        Input<string> realmId,
        InputList<string> defaultScopes)
    {
        return new ClientDefaultScopes(name, new ClientDefaultScopesArgs
        {
            RealmId = realmId,
            ClientId = client.Id,
            DefaultScopes = defaultScopes
        });
    }
}

