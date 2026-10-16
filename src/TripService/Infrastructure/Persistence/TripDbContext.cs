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
            
            // Bắt buộc Ignore thuộc tính State của State Pattern
            entity.Ignore(t => t.State);
        });
    }
}