using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClassroomBooking.Bookings.Data;

public sealed class BookingsDbContextFactory : IDesignTimeDbContextFactory<BookingsDbContext>
{
    public BookingsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<BookingsDbContext>()
            .UseNpgsql("Host=localhost;Database=classroom_booking;Username=booking;Password=dev",
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory_Bookings"))
            .Options;

        return new BookingsDbContext(options);
    }
}
