using Microsoft.Extensions.Diagnostics.HealthChecks;
using MongoDB.Driver;
using Platform.EventBus;
using Platform.ServiceDefaults;
using Reviews.Application;
using Reviews.Infrastructure;
using Reviews.Infrastructure.Indices;
using Reviews.Infrastructure.Seeding;
using Reviews.WebApi.ErrorHandling;
using Reviews.WebApi.Grpc;
using Reviews.WebApi.HealthChecks;
using Reviews.WebApi.IntegrationEvents;
using Reviews.WebApi.Mapping;
using Reviews.WebApi.Metrics;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddRabbitMQClient("messaging");
builder.Services.AddEventBus();

builder.Services.AddScoped<CourierUpdatedHandler>();
builder.Services.AddScoped<ProductRenamedHandler>();
builder.Services.AddHostedService<ReviewsCatalogEventsConsumer>();

builder.Services.AddGrpc(o => o.Interceptors.Add<LoggingInterceptor>());

builder.Services.AddSingleton<ReviewsMetrics>();

builder.Services.AddGrpcHealthChecks();

builder.Services.AddHealthChecks()
    .AddCheck<ReviewsHealthCheck>("reviews-check", tags: ["ready"])
    .AddMongoDb(
        sp => sp.GetRequiredService<IMongoClient>(),
        name: "reviews-db",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["database", "mongodb", "ready"],
        timeout: TimeSpan.FromSeconds(5));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddAutoMapper(cfg => cfg.AddProfile<ReviewMappingProfile>());

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Reviews.WebApi — Лабораторна робота №04 (Clean Architecture, CQRS, MongoDB)",
        Version = "v1"
    });
});

var app = builder.Build();

app.MapDefaultEndpoints();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();

    try
    {
        var indexConfigurator = services.GetRequiredService<IIndexConfigurator>();
        await indexConfigurator.EnsureIndexesAsync();

        var seeder = services.GetRequiredService<IDataSeeder>();
        await seeder.SeedAsync();
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Помилка при ініціалізації індексів або сідінгу MongoDB.");
    }
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment() || true)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Reviews.WebApi v1");
        c.RoutePrefix = "swagger";
    });
}

app.MapControllers();
app.MapGrpcService<ReviewsGrpcService>();
app.MapGrpcHealthChecksService();

app.Run();
