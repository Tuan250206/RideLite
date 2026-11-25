using MassTransit;
using Microsoft.OpenApi.Models;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using TripService.Application.Interfaces;
using TripService.Infrastructure.Consumers;
using TripService.Infrastructure.Messaging.Consumers;
using TripService.Infrastructure.Outbox;
using TripService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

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
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 1. Cấu hình DbContext
builder.Services.AddDbContext<TripDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
        ?? @"Server=.\SQLEXPRESS01;Database=TripDb;Trusted_Connection=True;TrustServerCertificate=True;"));

// 2. Đăng ký Chức năng Dependency Injection (DI)
builder.Services.AddScoped<ITripRepository, TripRepository>();
builder.Services.AddScoped<ITripService, TripService.Application.Services.TripService>();

// 3. Đăng ký Background Worker cho Transactional Outbox
builder.Services.AddHostedService<OutboxPublisherWorker>();

// 4. Cấu hình MassTransit + RabbitMQ
builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<DriverMatchedConsumer>();
    x.AddConsumer<NoDriverAvailableConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMQ:Host"] ?? "localhost",
            builder.Configuration["RabbitMQ:VirtualHost"] ?? "/",
            h =>
        {
            h.Username(builder.Configuration["RabbitMQ:Username"] ?? "guest");
            h.Password(builder.Configuration["RabbitMQ:Password"] ?? "guest");
        });

        // Sử dụng Raw JSON Deserializer nếu cần nhận payload JSON thô
        cfg.UseRawJsonDeserializer(RawSerializerOptions.All);

        cfg.ReceiveEndpoint("trip-service-driver-matched", e =>
        {
            e.ConfigureConsumer<DriverMatchedConsumer>(context);
        });

        cfg.ReceiveEndpoint("trip-service-no-driver-available", e =>
        {
            e.ConfigureConsumer<NoDriverAvailableConsumer>(context);
        });
    });
});

// 5. Cấu hình CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<TripDbContext>();
    dbContext.Database.Migrate();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "Healthy" }));

app.Run();