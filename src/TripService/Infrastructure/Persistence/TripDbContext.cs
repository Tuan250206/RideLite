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

            modelBuilder.Entity<Trip>(entity =>
            {
                entity.HasKey(t => t.TripId);
                
                // 1. Bỏ qua thuộc tính State của State Pattern
                entity.Ignore(t => t.State);

                // 2. Mapping VehicleType
                entity.Property(t => t.VehicleType)
                    .HasConversion<string>()
                    .HasMaxLength(20);

                // 3. XÓA TOÀN BỘ HasConversion CŨ CỦA DriverId, CHỈ ĐỂ LẠI DÒNG NÀY:
                entity.Property(t => t.DriverId)
                    .HasMaxLength(50)
                    .IsRequired(false);
                
                entity.Property(t => t.Status)
                    .HasMaxLength(30)
                    .UsePropertyAccessMode(PropertyAccessMode.Property);

                entity.Property(t => t.Distance).HasPrecision(18, 2);
                entity.Property(t => t.EstimatedTime).HasPrecision(18, 2);
                entity.Property(t => t.FinalFare).HasPrecision(18, 2);
                entity.Property(t => t.PaymentMethod)
                    .HasMaxLength(20)
                    .IsRequired();
                entity.Property(t => t.PaymentToken)
                    .HasMaxLength(200)
                    .IsRequired(false);
                entity.Property(t => t.PaymentMethodSelected)
                    .HasDefaultValue(false);
                
                entity.Property(t => t.PickupLat).HasPrecision(10, 6);
                entity.Property(t => t.PickupLng).HasPrecision(10, 6);
                entity.Property(t => t.DropoffLat).HasPrecision(10, 6);
                entity.Property(t => t.DropoffLng).HasPrecision(10, 6);
            });
        }
    }