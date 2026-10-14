using Microsoft.EntityFrameworkCore;
using TripService.Application.Interfaces;
using TripService.Infrastructure.Outbox;
using TripService.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// 1. Thêm Controllers
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// 2. Đăng ký DbContext (Dùng SQL Server)
builder.Services.AddDbContext<TripDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection") 
        ?? @"Server=.\SQLEXPRESS01;Database=TripDb;Trusted_Connection=True;TrustServerCertificate=True;"));

// 3. Đăng ký Repository
builder.Services.AddScoped<ITripRepository, TripRepository>();

// 4. Đăng ký Outbox Worker chạy ngầm đẩy tin nhắn sang RabbitMQ
builder.Services.AddHostedService<OutboxPublisherWorker>();

var app = builder.Build();

app.UseAuthorization();
app.MapControllers();

app.Run();