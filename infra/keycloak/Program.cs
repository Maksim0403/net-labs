using System.Collections.Generic;
using Pulumi;
using Pulumi.Keycloak;
using Pulumi.Keycloak.Inputs;
using Pulumi.Keycloak.OpenId;
using Pulumi.Keycloak.OpenId.Inputs;
using Keycloak.IaC;

return await Deployment.RunAsync(() =>
{
    // 1. Опис Realm: DevRealmDrivers (Критерій 11)
    var realm = new Realm("dev-realm", new RealmArgs
    {
        RealmName = "DevRealmDrivers",
        Enabled = true,
        DisplayName = "Dev Realm Drivers Platform",
        RegistrationAllowed = true,
        ResetPasswordAllowed = true,
        RememberMe = true,
        VerifyEmail = false
    });

    // 2. Resource Servers (orders-api, products-api, payments-api) (Критерій 11)
    var ordersResourceServer = ClientFactoryExtensions.CreateResourceServer(
        "orders-rs", realm.Id, "orders-api", "orders_secret_123");

    var productsResourceServer = ClientFactoryExtensions.CreateResourceServer(
        "products-rs", realm.Id, "products-api", "products_secret_123");

    var paymentsResourceServer = ClientFactoryExtensions.CreateResourceServer(
        "payments-rs", realm.Id, "payments-api", "payments_secret_123");

    // 3. Створення Scopes для кожного Resource Server (Таблиця 6)
    // orders-api scopes
    string[] ordersScopes = ["orders:read", "orders:create", "orders:update", "orders:delete", "orders:approve"];
    var ordersScopeResources = new Dictionary<string, ClientAuthorizationScope>();
    foreach (var scopeName in ordersScopes)
    {
        ordersScopeResources[scopeName] = new ClientAuthorizationScope($"scope-{scopeName}", new ClientAuthorizationScopeArgs
        {
            RealmId = realm.Id,
            ResourceServerId = ordersResourceServer.ResourceServerId,
            Name = scopeName,
            DisplayName = scopeName
        });
    }

    // products-api scopes
    string[] productsScopes = ["products:read", "products:create", "products:update", "products:delete", "products:publish"];
    var productsScopeResources = new Dictionary<string, ClientAuthorizationScope>();
    foreach (var scopeName in productsScopes)
    {
        productsScopeResources[scopeName] = new ClientAuthorizationScope($"scope-{scopeName}", new ClientAuthorizationScopeArgs
        {
            RealmId = realm.Id,
            ResourceServerId = productsResourceServer.ResourceServerId,
            Name = scopeName,
            DisplayName = scopeName
        });
    }

    // payments-api scopes
    string[] paymentsScopes = ["payments:read", "payments:process", "payments:refund"];
    var paymentsScopeResources = new Dictionary<string, ClientAuthorizationScope>();
    foreach (var scopeName in paymentsScopes)
    {
        paymentsScopeResources[scopeName] = new ClientAuthorizationScope($"scope-{scopeName}", new ClientAuthorizationScopeArgs
        {
            RealmId = realm.Id,
            ResourceServerId = paymentsResourceServer.ResourceServerId,
            Name = scopeName,
            DisplayName = scopeName
        });
    }

    // 4. Створення Realm-ролей (admin, manager, user, guest) (Критерій 11)
    var adminRole = new Role("role-admin", new RoleArgs
    {
        RealmId = realm.Id,
        Name = "admin",
        Description = "Адміністратор платформи — повний доступ до всіх сервісів, включно з payments-api"
    });

    var managerRole = new Role("role-manager", new RoleArgs
    {
        RealmId = realm.Id,
        Name = "manager",
        Description = "Менеджер — частковий доступ до orders та products, заборона payments"
    });

    var userRole = new Role("role-user", new RoleArgs
    {
        RealmId = realm.Id,
        Name = "user",
        Description = "Користувач — створення та перегляд замовлень, перегляд каталогу"
    });

    var guestRole = new Role("role-guest", new RoleArgs
    {
        RealmId = realm.Id,
        Name = "guest",
        Description = "Гість — лише публічний перегляд продуктів"
    });

    // 4.1. Permission Policies та Scope Permissions за матрицею (Таблиця 7)
    // Для кожного Resource Server створюємо Role Policies (admin, manager, user, guest)
    var rolePolicies = new Dictionary<string, ClientRolePolicy>();
    var resourceServers = new (string Key, Client Rs)[]
    {
        ("orders", ordersResourceServer),
        ("products", productsResourceServer),
        ("payments", paymentsResourceServer)
    };
    var roleEntries = new (string Name, Role Role)[]
    {
        ("admin", adminRole),
        ("manager", managerRole),
        ("user", userRole),
        ("guest", guestRole)
    };

    foreach (var (rsKey, rs) in resourceServers)
    {
        foreach (var (roleName, role) in roleEntries)
        {
            rolePolicies[$"{rsKey}-{roleName}"] = new ClientRolePolicy($"policy-{rsKey}-{roleName}", new ClientRolePolicyArgs
            {
                RealmId = realm.Id,
                ResourceServerId = rs.ResourceServerId,
                Name = $"{rsKey}-{roleName}-policy",
                Type = "role",
                DecisionStrategy = "UNANIMOUS",
                Logic = "POSITIVE",
                Roles =
                {
                    new ClientRolePolicyRoleArgs
                    {
                        Id = role.Id,
                        Required = true
                    }
                }
            });
        }
    }

    // Призначення scopes ролям на кожному Resource Server:
    // orders-api: admin (всі), manager (read, update, approve), user (read, create), guest (—)
    var ordersMatrix = new Dictionary<string, string[]>
    {
        ["orders:read"] = ["admin", "manager", "user"],
        ["orders:create"] = ["admin", "user"],
        ["orders:update"] = ["admin", "manager"],
        ["orders:delete"] = ["admin"],
        ["orders:approve"] = ["admin", "manager"]
    };
    foreach (var (scopeName, allowedRoles) in ordersMatrix)
    {
        var policyIds = new InputList<string>();
        foreach (var r in allowedRoles) policyIds.Add(rolePolicies[$"orders-{r}"].Id);

        _ = new ClientAuthorizationPermission($"perm-{scopeName}", new ClientAuthorizationPermissionArgs
        {
            RealmId = realm.Id,
            ResourceServerId = ordersResourceServer.ResourceServerId,
            Name = $"perm-{scopeName}",
            DecisionStrategy = "AFFIRMATIVE",
            Policies = policyIds,
            Scopes = { ordersScopeResources[scopeName].Id }
        });
    }

    // products-api: admin (всі), manager (read, update, publish), user (read), guest (read)
    var productsMatrix = new Dictionary<string, string[]>
    {
        ["products:read"] = ["admin", "manager", "user", "guest"],
        ["products:create"] = ["admin"],
        ["products:update"] = ["admin", "manager"],
        ["products:delete"] = ["admin"],
        ["products:publish"] = ["admin", "manager"]
    };
    foreach (var (scopeName, allowedRoles) in productsMatrix)
    {
        var policyIds = new InputList<string>();
        foreach (var r in allowedRoles) policyIds.Add(rolePolicies[$"products-{r}"].Id);

        _ = new ClientAuthorizationPermission($"perm-{scopeName}", new ClientAuthorizationPermissionArgs
        {
            RealmId = realm.Id,
            ResourceServerId = productsResourceServer.ResourceServerId,
            Name = $"perm-{scopeName}",
            DecisionStrategy = "AFFIRMATIVE",
            Policies = policyIds,
            Scopes = { productsScopeResources[scopeName].Id }
        });
    }

    // payments-api: ЛИШЕ admin! (manager, user, guest не мають доступу)
    foreach (var scopeName in paymentsScopes)
    {
        _ = new ClientAuthorizationPermission($"perm-{scopeName}", new ClientAuthorizationPermissionArgs
        {
            RealmId = realm.Id,
            ResourceServerId = paymentsResourceServer.ResourceServerId,
            Name = $"perm-{scopeName}",
            DecisionStrategy = "AFFIRMATIVE",
            Policies = { rolePolicies["payments-admin"].Id },
            Scopes = { paymentsScopeResources[scopeName].Id }
        });
    }

    // 5. Clients через фабрику (Критерій 12)
    // Postman — Authorization Code Flow
    var postmanClient = ClientFactoryExtensions.CreateAuthorizationCodeClient(
        "client-postman",
        realm.Id,
        "orders.postman",
        new InputList<string> { "https://oauth.pstmn.io/v1/callback" },
        clientSecret: "postman_secret_123",
        requirePkce: false);

    // Swagger UI — Public Client з PKCE
    var swaggerClient = ClientFactoryExtensions.CreateAuthorizationCodeClient(
        "client-swagger",
        realm.Id,
        "orders.swagger",
        new InputList<string> { "https://localhost:5001/swagger/oauth2-redirect.html" },
        clientSecret: null,
        requirePkce: true);

    // Aggregator / BFF — Client Credentials Flow
    var aggregatorClient = ClientFactoryExtensions.CreateClientCredentialsClient(
        "client-aggregator",
        realm.Id,
        "orders.aggregator",
        "aggregator_secret_123");

    // 6. Protocol Mappers та Default Scopes через extension-методи (Критерій 12)
    _ = postmanClient.AddAudienceMapper("orders-audience-mapper", realm.Id, "orders-api");
    _ = swaggerClient.AddAudienceMapper("swagger-audience-mapper", realm.Id, "orders-api");
    _ = aggregatorClient.AddAudienceMapper("aggregator-audience-mapper", realm.Id, "orders-api");
    _ = postmanClient.AddDefaultScopes("postman-default-scopes", realm.Id, new InputList<string> { "openid", "profile", "email", "roles" });

    // 7. Тестові користувачі для кожної ролі (Критерій 12)
    var aliceUser = new User("user-alice", new UserArgs
    {
        RealmId = realm.Id,
        Username = "alice",
        Email = "alice@example.com",
        FirstName = "Alice",
        LastName = "Admin",
        Enabled = true,
        EmailVerified = true,
        InitialPassword = new UserInitialPasswordArgs
        {
            Value = "Admin123!",
            Temporary = false
        }
    });

    var aliceRoles = new UserRoles("user-alice-roles", new UserRolesArgs
    {
        RealmId = realm.Id,
        UserId = aliceUser.Id,
        RoleIds = new InputList<string> { adminRole.Id }
    });

    var bobUser = new User("user-bob", new UserArgs
    {
        RealmId = realm.Id,
        Username = "bob",
        Email = "bob@example.com",
        FirstName = "Bob",
        LastName = "Manager",
        Enabled = true,
        EmailVerified = true,
        InitialPassword = new UserInitialPasswordArgs
        {
            Value = "Manager123!",
            Temporary = false
        }
    });

    var bobRoles = new UserRoles("user-bob-roles", new UserRolesArgs
    {
        RealmId = realm.Id,
        UserId = bobUser.Id,
        RoleIds = new InputList<string> { managerRole.Id }
    });

    var charlieUser = new User("user-charlie", new UserArgs
    {
        RealmId = realm.Id,
        Username = "charlie",
        Email = "charlie@example.com",
        FirstName = "Charlie",
        LastName = "User",
        Enabled = true,
        EmailVerified = true,
        InitialPassword = new UserInitialPasswordArgs
        {
            Value = "User1234!",
            Temporary = false
        }
    });

    var charlieRoles = new UserRoles("user-charlie-roles", new UserRolesArgs
    {
        RealmId = realm.Id,
        UserId = charlieUser.Id,
        RoleIds = new InputList<string> { userRole.Id }
    });

    var daveUser = new User("user-dave", new UserArgs
    {
        RealmId = realm.Id,
        Username = "dave",
        Email = "dave@example.com",
        FirstName = "Dave",
        LastName = "Guest",
        Enabled = true,
        EmailVerified = true,
        InitialPassword = new UserInitialPasswordArgs
        {
            Value = "Guest123!",
            Temporary = false
        }
    });

    var daveRoles = new UserRoles("user-dave-roles", new UserRolesArgs
    {
        RealmId = realm.Id,
        UserId = daveUser.Id,
        RoleIds = new InputList<string> { guestRole.Id }
    });

    // 8. Stack Outputs (Критерій 12)
    return new Dictionary<string, object?>
    {
        ["RealmUrl"] = Output.Format($"http://localhost:8080/realms/{realm.RealmName}"),
        ["AdminConsoleUrl"] = "http://localhost:8080/admin",
        ["ClientIds"] = Output.Create(new[] { "orders.postman", "orders.swagger", "orders.aggregator", "orders-api", "products-api", "payments-api" }),
        ["ClientSecrets"] = Output.CreateSecret(new Dictionary<string, string>
        {
            ["orders.postman"] = "postman_secret_123",
            ["orders.aggregator"] = "aggregator_secret_123",
            ["orders-api"] = "orders_secret_123",
            ["products-api"] = "products_secret_123",
            ["payments-api"] = "payments_secret_123"
        })
    };
});

