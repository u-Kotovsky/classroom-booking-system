using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace ClassroomBooking.Bookings.Data;

public sealed class BookingsDbContext : DbContext
{
    public BookingsDbContext(DbContextOptions<BookingsDbContext> options)
        : base(options)
    {
    }

    public DbSet<BookingEntity> Bookings => Set<BookingEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var booking = modelBuilder.Entity<BookingEntity>();

        booking.ToTable("Bookings");
        booking.HasKey(item => item.Id);
        booking.Property(item => item.Purpose).HasMaxLength(256).IsRequired();
        booking.Property(item => item.Status).HasMaxLength(32).IsRequired();
        booking.Property(item => item.Version).IsConcurrencyToken();
        booking.HasIndex(item => item.UserId);
        booking.HasIndex(item => item.Status);
        booking.HasIndex(item => new { item.ClassroomId, item.StartTime });
    }

    public static BookingsDbContext CreateForConnection(DbConnection connection) =>
        new(new DbContextOptionsBuilder<BookingsDbContext>()
            .UseSqlite(connection)
            .Options);
}
