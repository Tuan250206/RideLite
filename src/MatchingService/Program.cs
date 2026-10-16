using MassTransit;
using MatchingService.Application.Interfaces;
using MatchingService.Application.Services;
using MatchingService.Infrastructure.Messaging.Consumers;
using MatchingService.Infrastructure.Messaging;
using MatchingService.Infrastructure.MongoDB;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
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
    x.AddConsumer<TripCompletedConsumer>();
    x.AddConsumer<DriverRejectedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

        // Dùng Raw JSON toàn cục
        cfg.ClearSerialization();
        cfg.UseRawJsonSerializer();

        cfg.ReceiveEndpoint("trip-created-queue", e =>
        {
            e.ConfigureConsumeTopology = false;
            e.Bind("trip_events", s =>
            {
                s.RoutingKey = "tripcreatedevent";
                s.ExchangeType = "topic";
            });
            e.ConfigureConsumer<TripCreatedConsumer>(context);
        });

        cfg.ReceiveEndpoint("trip-completed-queue", e =>
        {
            e.ConfigureConsumeTopology = false;
            e.Bind("trip_events", s =>
            {
                s.RoutingKey = "tripcompletedevent";
                s.ExchangeType = "topic";
            });
            e.ConfigureConsumer<TripCompletedConsumer>(context);
        });

        cfg.ReceiveEndpoint("driver-rejected-queue", e =>
        {
            e.ConfigureConsumeTopology = false;
            e.Bind("trip_events", s =>
            {
                s.RoutingKey = "driverrejectedevent";
                s.ExchangeType = "topic";
            });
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

app.UseCors();
app.MapControllers();

app.Run();