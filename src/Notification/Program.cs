using MassTransit;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using MongoDB.Driver;
using NotificationService.Consumers;
using NotificationService.HealthChecks;
using NotificationService.Hubs;
using NotificationService.Middleware;
using NotificationService.Services;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

var serviceName = "notification-service";
var mongoConnectionString = builder.Configuration.GetConnectionString("MongoDb")
    ?? throw new InvalidOperationException("ConnectionStrings:MongoDb must be configured.");

builder.Services.AddSignalR();
builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoConnectionString));
builder.Services.AddSingleton<NotificationStore>();
builder.Services.AddSingleton<INotificationStore>(sp => sp.GetRequiredService<NotificationStore>());
builder.Services.AddSingleton<INotificationSender, SignalRNotificationSender>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        builder => builder
            .AllowAnyMethod()
            .AllowAnyHeader()
            .SetIsOriginAllowed((host) => true)
            .AllowCredentials());
});

builder.Services.AddHealthChecks()
    .AddCheck<MongoDbHealthCheck>("mongodb", tags: ["ready"])
    .AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: ["ready"]);

builder.Logging.AddOpenTelemetry(options =>
{
    options.IncludeFormattedMessage = true;
    options.IncludeScopes = true;
    options.AddOtlpExporter();
});

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(serviceName))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddSource("MassTransit")
        .AddOtlpExporter())
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddMeter("MassTransit")
        .AddMeter(NotificationTelemetry.MeterName)
        .AddOtlpExporter());

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<TripCreatedEventConsumer>();
    x.AddConsumer<DriverMatchedEventConsumer>();
    x.AddConsumer<NoDriverAvailableEventConsumer>();
    x.AddConsumer<TripCompletedEventConsumer>();
    x.AddConsumer<TripServiceCompletedEventConsumer>();
    x.AddConsumer<PaymentEventConsumer>();
    x.AddConsumer<PaymentCompletedEventConsumer>();
    x.AddConsumer<PaymentFailedEventConsumer>();
    x.AddConsumer<PaymentRefundedEventConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(
            builder.Configuration["RabbitMQ:Host"] ?? "localhost",
            builder.Configuration["RabbitMQ:VirtualHost"] ?? "/",
            h =>
        {
            h.Username(builder.Configuration["RabbitMQ:Username"]);
            h.Password(builder.Configuration["RabbitMQ:Password"]);
        });

        cfg.UseMessageRetry(retry => retry.Exponential(
            retryLimit: 5,
            minInterval: TimeSpan.FromSeconds(1),
            maxInterval: TimeSpan.FromSeconds(30),
            intervalDelta: TimeSpan.FromSeconds(2)));

        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();
await app.Services.GetRequiredService<NotificationStore>().EnsureIndexesAsync();

app.UseCors("AllowAll");
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHub<NotificationHub>("/notifications");

app.MapGet("/api/notifications/{userId}", async (
    string userId,
    int? take,
    NotificationStore notificationStore,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(userId))
    {
        return Results.BadRequest("User ID is required.");
    }

    var notifications = await notificationStore.GetForUserAsync(
        userId,
        Math.Clamp(take ?? 50, 1, 100),
        cancellationToken);
    return Results.Ok(notifications);
});

app.MapPatch("/api/notifications/{userId}/{notificationId:guid}/read", async (
    string userId,
    Guid notificationId,
    NotificationStore notificationStore,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(userId))
    {
        return Results.BadRequest("User ID is required.");
    }

    var updated = await notificationStore.MarkAsReadAsync(userId, notificationId, cancellationToken);
    return updated ? Results.NoContent() : Results.NotFound();
});

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.Run();