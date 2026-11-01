using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using PaymentService.Infrastructure.Persistence;
using PaymentService.Infrastructure.Repositories;
using PaymentService.Domain.Interfaces;
using PaymentService.Application.Services;
using PaymentService.Application.Interfaces;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using PaymentService.Domain.Entities;
using PaymentService.Domain.Common;
using PaymentService.Infrastructure.Services;
using PaymentService.Application.Factories;
using PaymentService.Application.Processors;
using MassTransit;
using PaymentService.Infrastructure.Messaging.Consumers;
using PaymentService.Infrastructure.Messaging;

try
{
    BsonSerializer.RegisterSerializer(new GuidSerializer(BsonType.String));
}
catch (BsonSerializationException) { }

// 2. Map thuộc tính khóa chính của Domain sang trường _id của MongoDB
if (!BsonClassMap.IsClassMapRegistered(typeof(PaymentAccounts)))
{
    BsonClassMap.RegisterClassMap<PaymentAccounts>(cm =>
    {
        cm.AutoMap();
        cm.MapIdProperty(c => c.AccountId); // Báo cho Mongo biết AccountId chính là trường _id
        cm.SetIgnoreExtraElements(true);    // Bỏ qua các trường thừa nếu có
    });
}

if (!BsonClassMap.IsClassMapRegistered(typeof(Payments)))
{
    BsonClassMap.RegisterClassMap<Payments>(cm =>
    {
        cm.AutoMap();
        cm.MapIdProperty(c => c.PaymentId); // PaymentId là _id
        cm.SetIgnoreExtraElements(true);
    });
}

if (!BsonClassMap.IsClassMapRegistered(typeof(LedgerEntries)))
{
    BsonClassMap.RegisterClassMap<LedgerEntries>(cm =>
    {
        cm.AutoMap();
        cm.MapIdProperty(c => c.EntryId);   // EntryId là _id
        cm.SetIgnoreExtraElements(true);
    });
}

var builder = WebApplication.CreateBuilder(args);

var mongoSettings = builder.Configuration
    .GetSection("MongoDbSettings")
    .Get<MongoDbSettings>() ?? new MongoDbSettings();

builder.Services.AddSingleton(mongoSettings);

// ---- Observability (từ nhánh integration) ----
builder.Logging.AddOpenTelemetry(options =>
{
    options.IncludeFormattedMessage = true;
    options.IncludeScopes = true;
    options.AddOtlpExporter();
});

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("payment-service"))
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

// Add services to the container.
builder.Services.AddOpenApi();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ---- MongoDB ----
builder.Services.AddSingleton<MongoDbContext>();

// ---- Repositories ----
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<IPaymentAccountRepository, PaymentAccountRepository>();
builder.Services.AddScoped<ILedgerEntryRepository, LedgerEntryRepository>();

// ---- Application services ----
builder.Services.AddScoped<IPaymentAccountService, PaymentAccountService>();
builder.Services.AddScoped<IPaymentService, PaymentProcessingService>();

builder.Services.AddScoped<IPaymentGateway, MockCardPaymentGateway>();

builder.Services.AddScoped<IPaymentMethodProcessorFactory, PaymentMethodProcessorFactory>();
builder.Services.AddScoped<IPaymentMethodProcessor, CardPaymentProcessor>();
builder.Services.AddScoped<IPaymentMethodProcessor, WalletPaymentProcessor>();

// ---- MassTransit + RabbitMQ ----
// Không hardcode host/credentials: docker-compose truyền RabbitMQ__Host/__Username/__Password,
// còn khi chạy local thì lấy từ appsettings.Development.json.
var rabbitMqHost = builder.Configuration["RabbitMQ:Host"] ?? "localhost";
var rabbitMqUser = builder.Configuration["RabbitMQ:Username"] ?? "guest";
var rabbitMqPass = builder.Configuration["RabbitMQ:Password"] ?? "guest";

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<TripCompletedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(rabbitMqHost, "/", h =>
        {
            h.Username(rabbitMqUser);
            h.Password(rabbitMqPass);
        });

        cfg.UseRawJsonDeserializer(RawSerializerOptions.All);

        cfg.ReceiveEndpoint("payment-service-trip-completed", e =>
        {
            // TripService hiện phát TripCompletedEvent từ namespace TripService.Application.Events.
            // Bind tay để nhận được message mà không phải sửa code bên TripService.
            // Nếu sau này họ đổi về namespace SwiftRide.Events thì dòng này thành dư, không gây lỗi.
            e.Bind("urn:message:TripService.Application.Events:TripCompletedEvent");
            e.ConfigureConsumer<TripCompletedConsumer>(context);
        });
    });
});

builder.Services.AddHostedService<PaymentOutboxWorker>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapGet("/health/live", () => Results.Ok(new { status = "Healthy" }));

app.UseAuthorization();
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var accountRepo = scope.ServiceProvider.GetRequiredService<IPaymentAccountRepository>();
    var systemAccount = await accountRepo.GetByIdAsync(SystemConstants.SystemAccountId);

    if (systemAccount == null)
    {
        var newSystemAccount = new PaymentAccounts
        {
            AccountId = SystemConstants.SystemAccountId,
            OwnerId = SystemConstants.SystemOwnerId,
            AccountType = "SYSTEM",
            Balance = 1_000_000_000m,
            Currency = "VND"
        };
        await accountRepo.AddPaymentAccountAsync(newSystemAccount);
    }
}

app.Run();
