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

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<MongoDbContext>();

builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<IPaymentAccountRepository, PaymentAccountRepository>();
builder.Services.AddScoped<ILedgerEntryRepository, LedgerEntryRepository>();

builder.Services.AddScoped<IPaymentAccountService, PaymentAccountService>();
builder.Services.AddScoped<IPaymentService, PaymentProcessingService>();

builder.Services.AddScoped<IPaymentGateway, MockCardPaymentGateway>();

builder.Services.AddScoped<IPaymentMethodProcessorFactory, PaymentMethodProcessorFactory>();
builder.Services.AddScoped<IPaymentMethodProcessor, CardPaymentProcessor>();
builder.Services.AddScoped<IPaymentMethodProcessor, WalletPaymentProcessor>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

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
