using Duende.IdentityServer.Models;

namespace Platform.IdentityServer;

public static class Config
{
    public static IEnumerable<IdentityResource> IdentityResources =>
        new IdentityResource[]
        {
            new IdentityResources.OpenId(),
            new IdentityResources.Profile()
        };

    public static IEnumerable<ApiScope> ApiScopes =>
        new ApiScope[]
        {
            new("orders.read", "Read access to Orders API"),
            new("orders.write", "Write access to Orders API"),
            new("orders.delete", "Delete access to Orders API"),
            new("orders.approve", "Approve access to Orders API"),
            new("orders_api", "Full access to Orders API"),

            new("products.read", "Read access to Products API"),
            new("products.write", "Write access to Products API"),
            new("products.delete", "Delete access to Products API"),
            new("products.publish", "Publish access to Products API"),
            new("products_api", "Full access to Products API"),

            new("payments.read", "Read access to Payments API"),
            new("payments.process", "Process payments in Payments API"),
            new("payments.refund", "Refund payments in Payments API"),
            new("payments_api", "Full access to Payments API")
        };

    public static IEnumerable<ApiResource> ApiResources =>
        new ApiResource[]
        {
            new("orders_api", "Orders API")
            {
                Scopes = { "orders.read", "orders.write", "orders_api" }
            },
            new("products_api", "Products API")
            {
                Scopes = { "products.read", "products.write", "products_api" }
            },
            new("payments_api", "Payments API")
            {
                Scopes = { "payments.read", "payments.process", "payments_api" }
            }
        };

    public static IEnumerable<Client> Clients =>
        new Client[]
        {
            // Postman — Authorization Code
            new()
            {
                ClientId = "postman",
                AllowedGrantTypes = GrantTypes.Code,
                ClientSecrets = { new Secret("secret".Sha256()) },
                RedirectUris = { "https://oauth.pstmn.io/v1/callback" },
                AllowedScopes =
                {
                    "openid", "profile",
                    "orders_api", "orders.read", "orders.write", "orders.delete", "orders.approve",
                    "products_api", "products.read", "products.write", "products.delete", "products.publish"
                },
                AllowOfflineAccess = true,
                RequirePkce = false
            },

            // Aggregator — Client Credentials (service-to-service)
            new()
            {
                ClientId = "aggregator_service",
                AllowedGrantTypes = GrantTypes.ClientCredentials,
                ClientSecrets = { new Secret("aggregator_secret".Sha256()) },
                AllowedScopes =
                {
                    "orders_api", "orders.read", "orders.write", "orders.delete", "orders.approve",
                    "products_api", "products.read", "products.write", "products.delete", "products.publish"
                }
            },

            // Swagger UI — public client з PKCE
            new()
            {
                ClientId = "swagger",
                AllowedGrantTypes = GrantTypes.Code,
                RequirePkce = true,
                RequireClientSecret = false,
                RedirectUris =
                {
                    "https://localhost:5001/swagger/oauth2-redirect.html",
                    "http://localhost:5001/swagger/oauth2-redirect.html",
                    "https://localhost:5002/swagger/oauth2-redirect.html",
                    "http://localhost:5002/swagger/oauth2-redirect.html"
                },
                AllowedCorsOrigins =
                {
                    "https://localhost:5001",
                    "http://localhost:5001",
                    "https://localhost:5002",
                    "http://localhost:5002"
                },
                 AllowedScopes = { "openid", "profile", "orders_api", "orders.read", "orders.write", "orders.delete", "orders.approve", "products_api", "products.read", "products.write", "products.delete", "products.publish" }
            }
        };
}

