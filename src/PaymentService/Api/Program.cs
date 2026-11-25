using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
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
using PaymentService.Infrastructure.Sagas;
using MassTransit;
using PaymentService.Infrastructure.Messaging.Consumers;
using PaymentService.Infrastructure.Messaging;
using System.Text;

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

var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = jwtSettings["Secret"]
    ?? throw new InvalidOperationException("JwtSettings:Secret is required.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings["Issuer"],
            ValidAudience = jwtSettings["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(secretKey)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization();

var mongoSettings = builder.Configuration
    .GetSection("MongoDbSettings")
    .Get<MongoDbSettings>() ?? new MongoDbSettings();

builder.Services.AddSingleton(mongoSettings);
var mongoConnectionString = mongoSettings.ConnectionString;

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
        .AddMeter(PaymentMetrics.MeterName)
        .AddOtlpExporter());

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

// Add services to the container.
builder.Services.AddOpenApi();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Nhập JWT token. Chỉ cần dán token, không cần thêm 'Bearer'."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
    });
});

// ---- MongoDB ----
builder.Services.AddSingleton<MongoDbContext>();
builder.Services.AddSingleton<PaymentService.Infrastructure.Persistence.MongoDbContext>();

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
    x.AddConsumer<ProcessPayoutConsumer>();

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
            e.Bind("urn:message:TripService.Application.Events:TripCompletedEvent");
            e.ConfigureSaga<TripPaymentState>(context);
        });
        cfg.ReceiveEndpoint("payment-service-process-payout", e =>
        {
            e.ConfigureConsumer<ProcessPayoutConsumer>(context);
        });
        cfg.UseMessageRetry(r => r.Exponential(
            retryLimit: 5, 
            minInterval: TimeSpan.FromSeconds(1), 
            maxInterval: TimeSpan.FromSeconds(30), 
            intervalDelta: TimeSpan.FromSeconds(2)));
    });
    x.AddSagaStateMachine<TripPaymentSaga, TripPaymentState>()
    .MongoDbRepository(r =>
    {
        r.Connection    = mongoConnectionString;
        r.DatabaseName  = "SwiftRidePayment";
        r.CollectionName = "TripPaymentSagas";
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

app.UseCors();
app.UseAuthentication();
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
