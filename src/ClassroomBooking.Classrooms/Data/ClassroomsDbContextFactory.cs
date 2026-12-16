using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClassroomBooking.Classrooms.Data;

public sealed class ClassroomsDbContextFactory : IDesignTimeDbContextFactory<ClassroomsDbContext>
{
    public ClassroomsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ClassroomsDbContext>()
            .UseNpgsql("Host=localhost;Database=classroom_booking;Username=booking;Password=dev",
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory_Classrooms"))
            .Options;

        return new ClassroomsDbContext(options);
    }
}
