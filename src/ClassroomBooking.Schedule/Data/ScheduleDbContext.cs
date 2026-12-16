using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace ClassroomBooking.Schedule.Data;

public sealed class ScheduleDbContext : DbContext
{
    public ScheduleDbContext(DbContextOptions<ScheduleDbContext> options)
        : base(options)
    {
    }

    public DbSet<ScheduleSlotEntity> Slots => Set<ScheduleSlotEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var slot = modelBuilder.Entity<ScheduleSlotEntity>();

        slot.ToTable("ScheduleSlots");
        slot.HasKey(item => item.Id);
        slot.Property(item => item.Status).HasMaxLength(32).IsRequired();
        slot.Property(item => item.BookingId).IsRequired(false);
        slot.HasIndex(item => item.BookingId).IsUnique().HasFilter("\"BookingId\" IS NOT NULL");
        slot.HasIndex(item => new { item.ClassroomId, item.StartTime, item.EndTime });
    }

    public static ScheduleDbContext CreateForConnection(DbConnection connection) =>
        new(new DbContextOptionsBuilder<ScheduleDbContext>()
            .UseNpgsql(connection)
            .Options);
}
