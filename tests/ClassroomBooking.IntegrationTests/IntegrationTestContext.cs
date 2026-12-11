using System.Globalization;
using ClassroomBooking.Bookings;
using ClassroomBooking.Bookings.Data;
using ClassroomBooking.Classrooms;
using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Contracts;
using ClassroomBooking.Schedule;
using ClassroomBooking.Schedule.Data;
using ClassroomBooking.Users;
using ClassroomBooking.Users.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging;

namespace ClassroomBooking.IntegrationTests;

internal sealed class IntegrationTestContext : IDisposable
{
    private readonly string _databasePath;
    private readonly IDbContextFactory<BookingsDbContext> _bookingsFactory;
    private readonly IDbContextFactory<ScheduleDbContext> _scheduleFactory;
    public static string DbTime(DateTime value) =>
    $"'{ContractTime.ToUtc(value).ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture)}'";
    public static string DbGuid(Guid value) => $"'{value.ToString().ToUpperInvariant()}'";

    public IntegrationTestContext()
    {
        Provider = new CapturingLoggerProvider();

        LoggerFactory = new LoggerFactory(
            new ILoggerProvider[] { Provider },
            new LoggerFilterOptions
            {
                Rules =
                {
                    new LoggerFilterRule(null, "Microsoft.EntityFrameworkCore", LogLevel.Warning, null)
                }
            });

        _databasePath = Path.Combine(Path.GetTempPath(), $"cb-int-{Guid.NewGuid():N}.db");
        var connectionString = $"Data Source={_databasePath};Pooling=False";

        _scheduleFactory = new TestDbContextFactory<ScheduleDbContext>(
            connectionString,
            "__EFMigrationsHistory_Schedule",
            options => new ScheduleDbContext(options));

        var classroomsFactory = new TestDbContextFactory<ClassroomsDbContext>(
            connectionString,
            "__EFMigrationsHistory_Classrooms",
            options => new ClassroomsDbContext(options));

        var usersFactory = new TestDbContextFactory<UsersDbContext>(
            connectionString,
            "__EFMigrationsHistory_Users",
            options => new UsersDbContext(options));

        _bookingsFactory = new TestDbContextFactory<BookingsDbContext>(
            connectionString,
            "__EFMigrationsHistory_Bookings",
            options => new BookingsDbContext(options));

        Schedule = new ScheduleService(
            _scheduleFactory,
            LoggerFactory.CreateLogger<ScheduleService>());

        Classrooms = new ClassroomService(
            classroomsFactory,
            Schedule,
            LoggerFactory.CreateLogger<ClassroomService>());

        Users = new UserService(
            usersFactory,
            LoggerFactory.CreateLogger<UserService>(),
            new PasswordHasher<UserEntity>());

        Bookings = new BookingService(
            _bookingsFactory,
            Schedule,
            Schedule,
            Schedule,
            Classrooms,
            Users,
            LoggerFactory.CreateLogger<BookingService>());
    }


    public async Task MigrateBookingsAsync(string? targetMigration)
    {
        await using var context = _bookingsFactory.CreateDbContext();
        context.GetService<IMigrator>().Migrate(targetMigration);
    }

    public async Task MigrateScheduleAsync(string? targetMigration)
    {
        await using var context = _scheduleFactory.CreateDbContext();
        context.GetService<IMigrator>().Migrate(targetMigration);
    }

    public async Task<IReadOnlyList<string>> GetTriggerNamesAsync()
    {
        await using var context = _bookingsFactory.CreateDbContext();
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT name FROM sqlite_master WHERE type = 'trigger' AND name LIKE 'trg_%' ORDER BY name;";
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }
        return names;
    }

    public ScheduleService Schedule { get; }
    public ClassroomService Classrooms { get; }
    public UserService Users { get; }
    public BookingService Bookings { get; }
    public CapturingLoggerProvider Provider { get; }
    public LoggerFactory LoggerFactory { get; }

    public bool HasLog(LogLevel level, string operation, string result, string? errorCode = null)
    {
        return Provider.Entries.Any(entry =>
            entry.Level == level &&
            GetString(entry.State, "Operation") == operation &&
            GetString(entry.State, "Result") == result &&
            (errorCode is null || GetString(entry.State, "ErrorCode") == errorCode));
    }

    public async Task ExecuteSqlAsync(string sql)
    {
        await using var context = _bookingsFactory.CreateDbContext();
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    public void Dispose()
    {
        foreach (var suffix in new[] { string.Empty, "-journal", "-wal", "-shm" })
        {
            var path = _databasePath + suffix;

            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        LoggerFactory.Dispose();
    }

    private static string? GetString(IReadOnlyDictionary<string, object?> state, string key)
    {
        return state.TryGetValue(key, out var value) ? value as string : null;
    }

    private sealed class TestDbContextFactory<TContext> : IDbContextFactory<TContext>
        where TContext : DbContext
    {
        private readonly DbContextOptions<TContext> _options;
        private readonly Func<DbContextOptions<TContext>, TContext> _creator;

        public TestDbContextFactory(
            string connectionString,
            string migrationsHistoryTable,
            Func<DbContextOptions<TContext>, TContext> creator)
        {
            _creator = creator;

            _options = new DbContextOptionsBuilder<TContext>()
                .UseSqlite(
                    connectionString,
                    sqlite => sqlite.MigrationsHistoryTable(migrationsHistoryTable))
                .Options;

            using var context = creator(_options);
            context.Database.Migrate();
        }

        public TContext CreateDbContext() => _creator(_options);
    }
}
