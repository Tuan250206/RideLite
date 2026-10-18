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
            });
        }
    }