using System.Diagnostics;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Correlation;
using Platform.Shared.Auth.Extensions;
using Yarp.ReverseProxy.Model;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddPlatformAuth(builder.Configuration, "platform-services");

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver()
    .AddTransforms(transformBuilder =>
    {
        transformBuilder.AddRequestTransform(context =>
        {
            var userId = context.HttpContext.User.GetUserId();
            if (!string.IsNullOrEmpty(userId))
            {
                context.ProxyRequest.Headers.Remove("X-User-Id");
                context.ProxyRequest.Headers.TryAddWithoutValidation("X-User-Id", userId);
            }
            return ValueTask.CompletedTask;
        });
    });

var app = builder.Build();

app.MapDefaultEndpoints();

// Наскрізний CorrelationId middleware перед проксіюванням
app.UseCorrelationId();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// Логування маршрутизації в Gateway
app.Use(async (context, next) =>
{
    var sw = Stopwatch.StartNew();
    var method = context.Request.Method;
    var path = context.Request.Path.Value ?? string.Empty;

    try
    {
        await next();
    }
    finally
    {
        sw.Stop();
        var proxyFeature = context.Features.Get<IReverseProxyFeature>();
        var routeId = proxyFeature?.Route?.Config?.RouteId ?? context.GetEndpoint()?.DisplayName ?? "direct";
        var clusterId = proxyFeature?.Cluster?.Config?.ClusterId ?? "none";
        var statusCode = context.Response.StatusCode;

        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogInformation(
            "Gateway routed request: Method: {Method}, Path: {Path}, RouteId: {RouteId}, ClusterId: {ClusterId}, StatusCode: {StatusCode}, DurationMs: {DurationMs}ms",
            method, path, routeId, clusterId, statusCode, sw.ElapsedMilliseconds);
    }
});

app.MapReverseProxy();

app.Run();

public partial class Program { }
