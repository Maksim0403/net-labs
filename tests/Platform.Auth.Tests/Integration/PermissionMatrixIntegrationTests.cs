using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Fleet.Api.Controllers;
using Fleet.Bll.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Platform.Shared.Auth.Extensions;
using Shipping.Api.Controllers;
using Shipping.Bll.Abstractions;
using Shipping.Bll.Dto;
using Xunit;

namespace Platform.Auth.Tests.Integration;

public class PermissionMatrixIntegrationTests : IClassFixture<WebApplicationFactory<Payments.Api.Controllers.PaymentsController>>
{
    private const string TestJwtSecret = "IntegrationTest_JwtSecret_MustBe32BytesLong!";
    private const string TestIssuer = "https://localhost:5000";

    private readonly WebApplicationFactory<Payments.Api.Controllers.PaymentsController> _paymentsFactory;

    public PermissionMatrixIntegrationTests(WebApplicationFactory<Payments.Api.Controllers.PaymentsController> paymentsFactory)
    {
        _paymentsFactory = paymentsFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("AuthSettings:JwtIssuer", TestIssuer);
            builder.UseSetting("AuthSettings:JwtAudience", "platform-services");
            builder.UseSetting("AuthSettings:JwtSecret", TestJwtSecret);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["AuthSettings:JwtIssuer"] = TestIssuer,
                    ["AuthSettings:JwtAudience"] = "platform-services",
                    ["AuthSettings:JwtSecret"] = TestJwtSecret
                });
            });
        });
    }

    private static string CreateKeycloakStyleJwt(string role, string[]? ordersScopes = null, string[]? productsScopes = null, string[]? paymentsScopes = null)
    {
        var permissions = new List<object>();
        if (ordersScopes is { Length: > 0 })
            permissions.Add(new { rsname = "orders-api", scopes = ordersScopes });
        if (productsScopes is { Length: > 0 })
            permissions.Add(new { rsname = "products-api", scopes = productsScopes });
        if (paymentsScopes is { Length: > 0 })
            permissions.Add(new { rsname = "payments-api", scopes = paymentsScopes });

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, $"test-{role}"),
            new(JwtRegisteredClaimNames.UniqueName, $"test.{role}"),
            new(ClaimTypes.Role, role),
            new("authorization", JsonSerializer.Serialize(new { permissions }))
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtSecret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: TestIssuer,
            audience: "platform-services",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(15),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string CreateRoleToken(string role) => role switch
    {
        "admin" => CreateKeycloakStyleJwt("admin",
            ["orders:read", "orders:create", "orders:update", "orders:delete", "orders:approve"],
            ["products:read", "products:create", "products:update", "products:delete", "products:publish"],
            ["payments:read", "payments:process", "payments:refund"]),
        "manager" => CreateKeycloakStyleJwt("manager",
            ["orders:read", "orders:update", "orders:approve"],
            ["products:read", "products:update", "products:publish"],
            null),
        "user" => CreateKeycloakStyleJwt("user",
            ["orders:read", "orders:create"],
            ["products:read"],
            null),
        "guest" => CreateKeycloakStyleJwt("guest",
            null,
            ["products:read"],
            null),
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    private static async Task<IHost> CreateOrdersAndProductsTestHostAsync()
    {
        var shipmentMock = new Mock<IShipmentService>();
        shipmentMock.Setup(s => s.GetCustomerShipmentsAsync(It.IsAny<long>(), It.IsAny<byte?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<ShipmentDto>());
        shipmentMock.Setup(s => s.CreateAsync(It.IsAny<CreateShipmentDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ShipmentDto(101, 1, "TRK-101", "Created", 0m, null, null, Array.Empty<ShipmentServiceDto>()));

        var catalogMock = new Mock<ICatalogService>();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AuthSettings:JwtIssuer"] = TestIssuer,
            ["AuthSettings:JwtAudience"] = "platform-services",
            ["AuthSettings:JwtSecret"] = TestJwtSecret
        });

        builder.Services.AddSingleton(shipmentMock.Object);
        builder.Services.AddSingleton(catalogMock.Object);
        builder.Services.AddPlatformAuth(builder.Configuration, "orders-api");
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(OrdersController).Assembly)
            .AddApplicationPart(typeof(ProductsController).Assembly);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    [Theory]
    [InlineData("GET", "/payments", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET", "/payments", "admin", HttpStatusCode.OK)]
    [InlineData("GET", "/payments", "manager", HttpStatusCode.Forbidden)]
    [InlineData("GET", "/payments", "user", HttpStatusCode.Forbidden)]
    [InlineData("GET", "/payments", "guest", HttpStatusCode.Forbidden)]
    [InlineData("POST", "/payments/process", "admin", HttpStatusCode.OK)]
    [InlineData("POST", "/payments/process", "manager", HttpStatusCode.Forbidden)]
    [InlineData("POST", "/payments/process", "user", HttpStatusCode.Forbidden)]
    [InlineData("POST", "/payments/refund", "admin", HttpStatusCode.OK)]
    [InlineData("POST", "/payments/refund", "manager", HttpStatusCode.Forbidden)]
    public async Task PaymentsEndpoints_EnforcePermissionMatrix(
        string method, string path, string? role, HttpStatusCode expected)
    {
        var client = _paymentsFactory.CreateClient();
        using var req = new HttpRequestMessage(new HttpMethod(method), path);
        if (role != null)
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateRoleToken(role));
        }

        if (method == "POST")
        {
            req.Content = JsonContent.Create(new { Amount = 100m, Currency = "UAH", Description = "Test", PaymentId = 1L, Reason = "Test" });
        }

        var response = await client.SendAsync(req);
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    // Orders (Table 3.3.1)
    [InlineData("GET", "/orders", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET", "/orders", "admin", HttpStatusCode.OK)]
    [InlineData("GET", "/orders", "manager", HttpStatusCode.OK)]
    [InlineData("GET", "/orders", "user", HttpStatusCode.OK)]
    [InlineData("GET", "/orders", "guest", HttpStatusCode.Forbidden)]
    [InlineData("POST", "/orders", "admin", HttpStatusCode.Created)]
    [InlineData("POST", "/orders", "manager", HttpStatusCode.Forbidden)]
    [InlineData("POST", "/orders", "user", HttpStatusCode.Created)]
    [InlineData("POST", "/orders", "guest", HttpStatusCode.Forbidden)]
    [InlineData("PUT", "/orders/1", "admin", HttpStatusCode.OK)]
    [InlineData("PUT", "/orders/1", "manager", HttpStatusCode.OK)]
    [InlineData("PUT", "/orders/1", "user", HttpStatusCode.Forbidden)]
    [InlineData("DELETE", "/orders/1", "admin", HttpStatusCode.NoContent)]
    [InlineData("DELETE", "/orders/1", "manager", HttpStatusCode.Forbidden)]
    [InlineData("DELETE", "/orders/1", "user", HttpStatusCode.Forbidden)]
    [InlineData("POST", "/orders/1/approve", "admin", HttpStatusCode.OK)]
    [InlineData("POST", "/orders/1/approve", "manager", HttpStatusCode.OK)]
    [InlineData("POST", "/orders/1/approve", "user", HttpStatusCode.Forbidden)]
    // Products (Table 3.3.2)
    [InlineData("GET", "/products", null, HttpStatusCode.Unauthorized)]
    [InlineData("GET", "/products", "admin", HttpStatusCode.OK)]
    [InlineData("GET", "/products", "manager", HttpStatusCode.OK)]
    [InlineData("GET", "/products", "user", HttpStatusCode.OK)]
    [InlineData("GET", "/products", "guest", HttpStatusCode.OK)]
    [InlineData("POST", "/products", "admin", HttpStatusCode.Created)]
    [InlineData("POST", "/products", "manager", HttpStatusCode.Forbidden)]
    [InlineData("PUT", "/products/1", "admin", HttpStatusCode.OK)]
    [InlineData("PUT", "/products/1", "manager", HttpStatusCode.OK)]
    [InlineData("PUT", "/products/1", "user", HttpStatusCode.Forbidden)]
    [InlineData("DELETE", "/products/1", "admin", HttpStatusCode.NoContent)]
    [InlineData("DELETE", "/products/1", "manager", HttpStatusCode.Forbidden)]
    [InlineData("POST", "/products/1/publish", "admin", HttpStatusCode.OK)]
    [InlineData("POST", "/products/1/publish", "manager", HttpStatusCode.OK)]
    [InlineData("POST", "/products/1/publish", "user", HttpStatusCode.Forbidden)]
    public async Task OrdersAndProductsEndpoints_EnforcePermissionMatrix(
        string method, string path, string? role, HttpStatusCode expected)
    {
        using var host = await CreateOrdersAndProductsTestHostAsync();
        var client = host.GetTestClient();

        using var req = new HttpRequestMessage(new HttpMethod(method), path);
        if (role != null)
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CreateRoleToken(role));
        }

        if (method == "POST" && path == "/orders")
        {
            req.Content = JsonContent.Create(new CreateShipmentDto
            {
                CustomerId = 1,
                SenderAddress = "Sender address",
                RecipientName = "Recipient",
                RecipientPhone = "+380501234567",
                RecipientAddress = "Recipient address",
                WeightKg = 1,
                Items = [new CreateShipmentItemDto { ServiceTypeId = 1 }]
            });
        }
        else if (method == "PUT" && path.StartsWith("/orders/"))
        {
            req.Content = JsonContent.Create("InTransit");
        }
        else if (method == "POST" && path == "/products")
        {
            req.Content = JsonContent.Create(new { Name = "Express", Price = 199m });
        }
        else if (method == "PUT" && path.StartsWith("/products/"))
        {
            req.Content = JsonContent.Create(new { Name = "Express Updated", Price = 249m });
        }

        var response = await client.SendAsync(req);
        Assert.Equal(expected, response.StatusCode);
    }
}
