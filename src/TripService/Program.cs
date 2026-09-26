using MassTransit;
using Microsoft.OpenApi.Models;
using TripService.Services; // Thêm namespace này

var builder = WebApplication.CreateBuilder(args);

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
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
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

app.Run();