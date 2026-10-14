using Microsoft.EntityFrameworkCore;
using TripService.Domain;

namespace TripService.Infrastructure.Persistence;

public class TripDbContext : DbContext
{
    public TripDbContext(DbContextOptions<TripDbContext> options) : base(options) { }

    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<TripOutbox> TripOutboxes => Set<TripOutbox>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Cấu hình bảng Trips
        modelBuilder.Entity<Trip>(entity =>
        {
            entity.HasKey(t => t.TripId);

            entity.Property(t => t.PickupAddress).HasMaxLength(255).IsRequired();
            entity.Property(t => t.DropoffAddress).HasMaxLength(255).IsRequired();
            entity.Property(t => t.PickupLat).HasColumnType("decimal(9,6)");
            entity.Property(t => t.PickupLng).HasColumnType("decimal(9,6)");
            entity.Property(t => t.DropoffLat).HasColumnType("decimal(9,6)");
            entity.Property(t => t.DropoffLng).HasColumnType("decimal(9,6)");

            // Chuyển đổi Enum VehicleType sang dạng String/Int trong DB
            entity.Property(t => t.VehicleType)
                  .HasConversion<string>()
                  .HasMaxLength(20);

            entity.Property(t => t.Status).HasMaxLength(30).IsRequired();
            entity.Property(t => t.DriverId).HasMaxLength(100);
            entity.Property(t => t.Distance).HasColumnType("decimal(10,2)");
            entity.Property(t => t.EstimatedTime).HasColumnType("decimal(10,2)");
            entity.Property(t => t.FinalFare).HasColumnType("decimal(12,2)");

            entity.Ignore(t => t.State); // EF Core không lưu object State Pattern trực tiếp
        });

        // Cấu hình bảng TripOutbox
        modelBuilder.Entity<TripOutbox>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.EventType).HasMaxLength(100).IsRequired();
            entity.Property(o => o.Payload).HasColumnType("nvarchar(max)").IsRequired();
        });
    }
}