using MassTransit;
using MatchingService.Application.Interfaces;
using MatchingService.Application.Services;
using MatchingService.Domain.Services;
using MatchingService.Domain.Strategies;
using MatchingService.Infrastructure.Messaging.Consumers;
using MatchingService.Infrastructure.Messaging;
using MatchingService.Infrastructure.MongoDB;
using MatchingService.Infrastructure.Repositories;
using Microsoft.OpenApi.Models;
using MongoDB.Driver;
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

// Đăng ký cấu hình MongoDB
builder.Services.Configure<MongoDbSettings>(
    builder.Configuration.GetSection("MongoDbSettings"));

// Đăng ký IMongoDatabase (nếu chưa có trong DI)
builder.Services.AddSingleton<IMongoDatabase>(sp =>
{
    var settings = builder.Configuration.GetSection("MongoDbSettings").Get<MongoDbSettings>();
    if (settings is null) throw new InvalidOperationException("MongoDbSettings is required.");
    var client = new MongoClient(settings.ConnectionString);
    return client.GetDatabase(settings.DatabaseName);
});

// Đăng ký các Service gốc của Matching
builder.Services.AddSingleton<IDriverRepository, MongoDriverRepository>();
builder.Services.AddSingleton<IMatchingAttemptService, MatchingAttemptService>();

// --- ĐĂNG KÝ CÁC THÀNH PHẦN PRICING ---
builder.Services.AddSingleton<IPricingConfigRepository>(sp => 
    new MongoPricingConfigRepository(
        sp.GetRequiredService<IMongoDatabase>(),
        builder.Configuration["Pricing:Mongo:CollectionName"] ?? "PricingConfigs",
        TimeSpan.FromSeconds(builder.Configuration.GetValue("Pricing:Mongo:TimeoutSeconds", 5))));

// Đăng ký các chiến lược tính giá (Strategy Pattern)
builder.Services.AddSingleton<IPricingStrategy, StandardPricingStrategy>();
builder.Services.AddSingleton<IPricingStrategy, SurgePricingStrategy>();
builder.Services.AddSingleton<IPricingStrategy, PromoPricingStrategy>();

builder.Services.AddSingleton<IPricingStrategyResolver, PricingStrategyResolver>();
builder.Services.AddSingleton<RoundingPolicy>(_ => new RoundingPolicy(2, MidpointRounding.AwayFromZero));
builder.Services.AddSingleton(TimeProvider.System);

// Đăng ký QuotePricingService với chiến lược mặc định là "Standard"
var defaultPricingStrategy = builder.Configuration["Pricing:DefaultStrategy"] ?? "Standard";
if (!new[] { "Standard", "Surge", "Promo" }.Contains(defaultPricingStrategy, StringComparer.OrdinalIgnoreCase))
    throw new InvalidOperationException("Pricing:DefaultStrategy must be Standard, Surge or Promo.");
builder.Services.AddTransient<QuotePricingService>(sp => new QuotePricingService(
    sp.GetRequiredService<IPricingConfigRepository>(),
    sp.GetRequiredService<IPricingStrategyResolver>(),
    sp.GetRequiredService<RoundingPolicy>(),
    sp.GetRequiredService<TimeProvider>(),
    defaultPricingStrategy
));
// ----------------------------------------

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
    x.AddConsumer<TripCompletedConsumer>();        // trả tài xế về RẢNH khi chuyến Completed
    x.AddConsumer<DriverRejectedConsumer>();       // tài xế từ chối → tìm tài xế khác
    x.AddConsumer<DriverTripCancelledConsumer>();  // huỷ chuyến → trả tài xế về rảnh

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMQ:Host"] ?? "localhost",
            builder.Configuration["RabbitMQ:VirtualHost"] ?? "/",
            h =>
        {
            h.Username(builder.Configuration["RabbitMQ:Username"] ?? "guest");
            h.Password(builder.Configuration["RabbitMQ:Password"] ?? "guest");
        });

        // Cấu hình MassTransit đọc JSON không phân biệt hoa thường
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