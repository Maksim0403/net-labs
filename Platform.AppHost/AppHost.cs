var builder = DistributedApplication.CreateBuilder(args);

var password = builder.AddParameter(
    "sql-password",
    builder.Configuration["Parameters:sql-password"] ?? "Your_Strong_Password123!",
    publishValueAsDefault: false,
    secret: true);

var jwtSecret = builder.AddParameter(
    "jwt-secret",
    builder.Configuration["Parameters:jwt-secret"] ?? "DevOnly_PlatformSecretKey_AtLeast32BytesLong!",
    publishValueAsDefault: false,
    secret: true);

var sql = builder.AddSqlServer("sql", password).WithDataVolume();

var shippingDb = sql.AddDatabase("ShippingDb", "ShippingDb");
var fleetDb = sql.AddDatabase("FleetDb", "FleetDb");
var identityDb = sql.AddDatabase("IdentityDb", "IdentityDb");
var identityServerDb = sql.AddDatabase("IdentityServerDb", "IdentityServerDb");

var mongoPassword = builder.AddParameter(
    "mongo-password",
    builder.Configuration["Parameters:mongo-password"] ?? "Mongo_Strong_Password123!",
    publishValueAsDefault: false,
    secret: true);

var mongodb = builder.AddMongoDB("mongodb", password: mongoPassword).WithDataVolume();
var trackingDb = mongodb.AddDatabase("trackingdb", "trackingdb");

// Redis для розподіленого кешування (Лаб. 07)
var redis = builder.AddRedis("redis").WithDataVolume();

// RabbitMQ для асинхронного обміну повідомленнями (Лаб. 08)
var rabbit = builder.AddRabbitMQ("messaging")
    .WithDataVolume()
    .WithManagementPlugin();

// Keycloak + PostgreSQL (Лаб. 09, Траєкторія А — контейнер з PostgreSQL і постійним сховищем)
var pgPassword = builder.AddParameter(
    "pg-password",
    builder.Configuration["Parameters:pg-password"] ?? "Postgres_Strong_Password123!",
    publishValueAsDefault: false,
    secret: true);

var keycloakPostgres = builder.AddPostgres("keycloak-postgres", password: pgPassword)
    .WithDataVolume();
var keycloakDb = keycloakPostgres.AddDatabase("keycloakdb", "keycloakdb");

var keycloak = builder.AddContainer("keycloak", "quay.io/keycloak/keycloak", "26.0")
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin123")
    .WithEnvironment("KC_DB", "postgres")
    .WithEnvironment("KC_DB_URL", "jdbc:postgresql://keycloak-postgres:5432/keycloakdb")
    .WithEnvironment("KC_DB_USERNAME", "postgres")
    .WithEnvironment("KC_DB_PASSWORD", pgPassword)
    .WithHttpEndpoint(port: 8080, targetPort: 8080, name: "http")
    .WithArgs("start-dev")
    .WaitFor(keycloakDb);

var databaseInitializer = builder
    .AddProject<Projects.Platform_DatabaseInitializer>("shipping-db-init")
    .WithReference(shippingDb)
    .WaitFor(sql);

// Auth Service — ASP.NET Identity + JWT (Лаб. 09, Ч.1)
var authApi = builder.AddProject<Projects.Auth_Api>("auth-api")
    .WithReference(identityDb)
    .WaitFor(sql)
    .WithEnvironment("JwtSettings__SecretKey", jwtSecret)
    .WithHttpHealthCheck("/health")
    .WithHttpEndpoint(port: 5011, name: "http")
    .WithExternalHttpEndpoints();

// Duende IdentityServer — OAuth 2.0 / OIDC (Лаб. 09, Ч.2)
var identityServer = builder.AddProject<Projects.Platform_IdentityServer>("identityserver")
    .WithReference(identityServerDb)
    .WaitFor(sql)
    .WithHttpHealthCheck("/health")
    .WithHttpEndpoint(port: 5012, name: "http")
    .WithExternalHttpEndpoints();

var shippingApi = builder.AddProject<Projects.Shipping_Api>("shipping-api")
    .WithReference(shippingDb)
    .WaitForCompletion(databaseInitializer)
    .WaitFor(sql)
    .WithReference(rabbit)
    .WaitFor(rabbit)
    .WithEnvironment("AuthSettings__JwtSecret", jwtSecret)
    .WithEnvironment("AuthSettings__IdentityServerAuthority", identityServer.GetEndpoint("http"))
    .WithEnvironment("AuthSettings__KeycloakAuthority", "http://localhost:8080/realms/DevRealmDrivers")
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

var fleetApi = builder.AddProject<Projects.Fleet_Api>("fleet-api")
    .WithReference(fleetDb)
    .WaitFor(sql)
    .WithReference(redis)
    .WaitFor(redis)
    .WithReference(rabbit)
    .WaitFor(rabbit)
    .WithEnvironment("AuthSettings__JwtSecret", jwtSecret)
    .WithEnvironment("AuthSettings__IdentityServerAuthority", identityServer.GetEndpoint("http"))
    .WithEnvironment("AuthSettings__KeycloakAuthority", "http://localhost:8080/realms/DevRealmDrivers")
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

var reviewsWebApi = builder.AddProject<Projects.Reviews_WebApi>("reviews-webapi")
    .WithReference(trackingDb)
    .WaitFor(mongodb)
    .WithReference(rabbit)
    .WaitFor(rabbit)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

// Payments Service — Permission-based демо-сервіс (Лаб. 09, Ч.3)
var paymentsApi = builder.AddProject<Projects.Payments_Api>("payments-api")
    .WithEnvironment("AuthSettings__JwtSecret", jwtSecret)
    .WithEnvironment("AuthSettings__IdentityServerAuthority", identityServer.GetEndpoint("http"))
    .WithEnvironment("AuthSettings__KeycloakAuthority", "http://localhost:8080/realms/DevRealmDrivers")
    .WithHttpHealthCheck("/health")
    .WithHttpEndpoint(port: 5003, name: "http")
    .WithExternalHttpEndpoints();

var aggregator = builder.AddProject<Projects.Platform_Aggregator>("aggregator")
    .WithReference(shippingApi)
    .WithReference(fleetApi)
    .WithReference(reviewsWebApi)
    .WithReference(authApi)
    .WithReference(identityServer)
    .WithReference(paymentsApi)
    .WithReference(redis)
    .WaitFor(shippingApi)
    .WaitFor(fleetApi)
    .WaitFor(reviewsWebApi)
    .WaitFor(authApi)
    .WaitFor(identityServer)
    .WithEnvironment("IdentityServer__Authority", identityServer.GetEndpoint("http"))
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

var gateway = builder.AddProject<Projects.Platform_ApiGateway>("gateway")
    .WithReference(authApi)
    .WithReference(identityServer)
    .WithReference(shippingApi)
    .WithReference(fleetApi)
    .WithReference(reviewsWebApi)
    .WithReference(paymentsApi)
    .WithReference(aggregator)
    .WaitFor(authApi)
    .WaitFor(aggregator)
    .WithEnvironment("AuthSettings__JwtSecret", jwtSecret)
    .WithEnvironment("AuthSettings__IdentityServerAuthority", identityServer.GetEndpoint("http"))
    .WithEnvironment("AuthSettings__KeycloakAuthority", "http://localhost:8080/realms/DevRealmDrivers")
    .WithHttpHealthCheck("/health")
    .WithHttpEndpoint(port: 5000, name: "http")
    .WithExternalHttpEndpoints();

builder.Build().Run();
