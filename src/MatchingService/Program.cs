using MassTransit;
using MatchingService.Consumers;
using MatchingService.Extensions;
using MatchingService.Services;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddPricingModule(builder.Configuration);
// Đăng ký cấu hình MongoDB
builder.Services.Configure<MongoDbSettings>(
    builder.Configuration.GetSection("MongoDbSettings"));

builder.Services.AddSingleton<MongoDbService>();
builder.Services.AddSingleton<MatchingAttemptService>();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<TripCreatedConsumer>();
    x.AddConsumer<TripCompletedConsumer>();
    x.AddConsumer<DriverRejectedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

        cfg.ReceiveEndpoint("trip-created-queue", e =>
        {
            e.ConfigureConsumer<TripCreatedConsumer>(context);
        });

        cfg.ReceiveEndpoint("trip-completed-queue", e =>
        {
            e.ConfigureConsumer<TripCompletedConsumer>(context);
        });

        cfg.ReceiveEndpoint("driver-rejected-queue", e =>
        {
            e.ConfigureConsumer<DriverRejectedConsumer>(context);
        });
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

app.MapControllers();

app.Run();