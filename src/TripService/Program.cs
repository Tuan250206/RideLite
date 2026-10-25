using MassTransit;
using Microsoft.OpenApi.Models;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using TripService.Services; // Thêm namespace này

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddOpenTelemetry(options =>
{
    options.IncludeFormattedMessage = true;
    options.IncludeScopes = true;
    options.AddOtlpExporter();
});

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("trip-service"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddSource("MassTransit")
        .AddOtlpExporter())
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddOtlpExporter());

builder.Services.AddControllers();

// Đăng ký TripMongoDbService (Singleton hoặc Transient)
builder.Services.AddSingleton<TripMongoDbService>();

// Đăng ký MassTransit
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<TripService.Consumers.DriverMatchedConsumer>();
    // Bổ sung Consumer mới
    x.AddConsumer<TripService.Consumers.NoDriverAvailableConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMQ:Host"] ?? "localhost",
            builder.Configuration["RabbitMQ:VirtualHost"] ?? "/",
            h =>
        {
            h.Username(builder.Configuration["RabbitMQ:Username"] ?? "guest");
            h.Password(builder.Configuration["RabbitMQ:Password"] ?? "guest");
        });

        cfg.ReceiveEndpoint("driver-matched-queue", e =>
        {
            e.ConfigureConsumer<TripService.Consumers.DriverMatchedConsumer>(context);
        });

        // Đăng ký Endpoint nhận thông báo không có tài xế
        cfg.ReceiveEndpoint("no-driver-available-queue", e =>
        {
            e.ConfigureConsumer<TripService.Consumers.NoDriverAvailableConsumer>(context);
        });
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "TripService API", Version = "v1" });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "TripService v1"));
}

app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "Healthy" }));

app.Run();