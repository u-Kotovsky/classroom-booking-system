using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClassroomBooking.Bookings.Data;

public sealed class BookingsDbContextFactory : IDesignTimeDbContextFactory<BookingsDbContext>
{
    public BookingsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<BookingsDbContext>()
            .UseSqlite(
                "Data Source=app.db",
                sqlite => sqlite.MigrationsHistoryTable("__EFMigrationsHistory_Bookings"))
            .Options;

        return new BookingsDbContext(options);
    }
}
