using MassTransit;
using Microsoft.EntityFrameworkCore;
using TripService.Application.Interfaces;
using TripService.Infrastructure.Consumers;
using TripService.Infrastructure.Outbox;
using TripService.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddDbContext<TripDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
        ?? @"Server=.\SQLEXPRESS01;Database=TripDb;Trusted_Connection=True;TrustServerCertificate=True;"));

builder.Services.AddScoped<ITripRepository, TripRepository>();
builder.Services.AddHostedService<OutboxPublisherWorker>();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<DriverMatchedConsumer>();
    x.AddConsumer<NoDriverAvailableConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("127.0.0.1", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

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

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors();
app.UseAuthorization();
app.MapControllers();

app.Run();