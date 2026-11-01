using MassTransit;
using MatchingService.Application.Interfaces;
using MatchingService.Application.Services;
using MatchingService.Infrastructure.Messaging.Consumers;
using MatchingService.Infrastructure.Messaging;
using MatchingService.Infrastructure.MongoDB;
using Microsoft.OpenApi.Models;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddOpenTelemetry(options =>
{
    options.IncludeFormattedMessage = true;
    options.IncludeScopes = true;
    options.AddOtlpExporter();
});

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("matching-service"))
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
// builder.Services.AddPricingModule(builder.Configuration);
// Đăng ký cấu hình MongoDB
builder.Services.Configure<MongoDbSettings>(
    builder.Configuration.GetSection("MongoDbSettings"));

builder.Services.AddSingleton<IDriverRepository, MongoDriverRepository>();
builder.Services.AddSingleton<IMatchingAttemptService, MatchingAttemptService>();
builder.Services.AddSingleton<ITripEventPublisher, RabbitMqTripEventPublisher>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(
                "http://127.0.0.1:5500",
                "http://localhost:5500")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<TripCreatedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMQ:Host"] ?? "localhost",
            builder.Configuration["RabbitMQ:VirtualHost"] ?? "/",
            h =>
        {
            h.Username(builder.Configuration["RabbitMQ:Username"] ?? "guest");
            h.Password(builder.Configuration["RabbitMQ:Password"] ?? "guest");
        });

        // Cấu hình MassTransit đọc JSON không phân biệt hoa thường (camelCase -> PascalCase)
        cfg.ConfigureJsonSerializerOptions(options =>
        {
            options.PropertyNameCaseInsensitive = true;
            return options;
        });

        cfg.ConfigureEndpoints(context);
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "MatchingService API", Version = "v1" });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "MatchingService v1"));
}

app.UseCors();
app.MapControllers();
app.MapGet("/health/live", () => Results.Ok(new { status = "Healthy" }));

app.Run();