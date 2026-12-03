using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;
using Platform.EventBus;
using Platform.ServiceDefaults;
using Platform.Shared.Auth.Extensions;
using Shipping.Api.ErrorHandling;
using Shipping.Api.Grpc;
using Shipping.Api.HealthChecks;
using Shipping.Api.IntegrationEvents;
using Shipping.Api.Metrics;
using Shipping.Bll.Abstractions;
using Shipping.Bll.Mapping;
using Shipping.Bll.Services;
using Shipping.Dal;
using Shipping.Dal.Abstractions;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddRabbitMQClient("messaging");
builder.Services.AddEventBus();

builder.Services.AddScoped<ProductPriceChangedHandler>();
builder.Services.AddScoped<ProductRenamedHandler>();
builder.Services.AddScoped<CourierUpdatedHandler>();
builder.Services.AddHostedService<CatalogEventsConsumer>();

builder.Services.AddGrpc(o => o.Interceptors.Add<LoggingInterceptor>());

builder.Services.AddSingleton<ShippingMetrics>();
builder.Services.AddSingleton<OrderMetrics>();

var connectionString = builder.Configuration.GetConnectionString("ShippingDb")
    ?? throw new InvalidOperationException("Connection string 'ShippingDb' is missing");

builder.Services.AddGrpcHealthChecks();

builder.Services.AddHealthChecks()
    .AddCheck<ShippingHealthCheck>("shipping-check", tags: ["ready"])
    .AddSqlServer(
        connectionString: connectionString,
        name: "orders-db",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["database", "sql", "ready"],
        timeout: TimeSpan.FromSeconds(5))
    .AddSqlServer(
        connectionString: connectionString,
        name: "shipping-db",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["database", "sql", "ready"],
        timeout: TimeSpan.FromSeconds(5));

builder.Services.AddScoped<IUnitOfWork>(_ => new UnitOfWork(connectionString));
builder.Services.AddScoped<IShipmentService, ShipmentService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();

builder.Services.AddAutoMapper(cfg => cfg.AddProfile<ShippingProfile>());

builder.Services.AddPlatformAuth(builder.Configuration, "orders-api");

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Shipping (Orders) API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using Bearer scheme.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
    ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

var app = builder.Build();

app.MapDefaultEndpoints();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGrpcService<ShippingGrpcService>();
app.MapGrpcHealthChecksService();

app.Run();

public partial class Program { }
