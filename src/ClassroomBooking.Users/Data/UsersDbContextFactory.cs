using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClassroomBooking.Users.Data;

public sealed class UsersDbContextFactory : IDesignTimeDbContextFactory<UsersDbContext>
{
    public UsersDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<UsersDbContext>()
            .UseNpgsql("Host=localhost;Database=classroom_booking;Username=booking;Password=dev",
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory_Users"))
            .Options;

        return new UsersDbContext(options);
    }
}
