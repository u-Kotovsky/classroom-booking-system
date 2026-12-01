using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClassroomBooking.Classrooms.Data;

public sealed class ClassroomsDbContextFactory : IDesignTimeDbContextFactory<ClassroomsDbContext>
{
    public ClassroomsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ClassroomsDbContext>()
            .UseSqlite(
                "Data Source=app.db",
                sqlite => sqlite.MigrationsHistoryTable("__EFMigrationsHistory_Classrooms"))
            .Options;

        return new ClassroomsDbContext(options);
    }
}
