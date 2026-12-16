using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClassroomBooking.Schedule.Data;

public sealed class ScheduleDbContextFactory : IDesignTimeDbContextFactory<ScheduleDbContext>
{
    public ScheduleDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ScheduleDbContext>()
            .UseNpgsql("Host=localhost;Database=classroom_booking;Username=booking;Password=dev",
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory_Schedule"))
            .Options;

        return new ScheduleDbContext(options);
    }
}
