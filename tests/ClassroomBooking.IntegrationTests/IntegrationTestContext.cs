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
using Npgsql;

namespace ClassroomBooking.IntegrationTests;

internal sealed class IntegrationTestContext : IDisposable
{
    private readonly string _databaseName;
    private readonly IDbContextFactory<BookingsDbContext> _bookingsFactory;
    private readonly IDbContextFactory<ScheduleDbContext> _scheduleFactory;

    // Postgres uses microsecond precision (6 digits) and requires explicit timezone offset for raw SQL
    public static string DbTime(DateTime value) =>
        $"'{ContractTime.ToUtc(value).ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture)}+00'";

    // Postgres handles Guids natively, no uppercase needed
    public static string DbGuid(Guid value) => $"'{value}'";

    public IntegrationTestContext()
    {
        Provider = new CapturingLoggerProvider();
        LoggerFactory = new LoggerFactory(
            new ILoggerProvider[] { Provider },
            new LoggerFilterOptions { Rules = { new LoggerFilterRule(null, "Microsoft.EntityFrameworkCore", LogLevel.Warning, null) } });

        _databaseName = $"cb_int_{Guid.NewGuid():N}";
        PostgresTestServer.CreateDatabase(_databaseName);
        var connectionString = $"{PostgresTestServer.BaseConnectionString};Database={_databaseName}";

        _scheduleFactory = new TestDbContextFactory<ScheduleDbContext>(connectionString, "__EFMigrationsHistory_Schedule", o => new ScheduleDbContext(o));
        var classroomsFactory = new TestDbContextFactory<ClassroomsDbContext>(connectionString, "__EFMigrationsHistory_Classrooms", o => new ClassroomsDbContext(o));
        var usersFactory = new TestDbContextFactory<UsersDbContext>(connectionString, "__EFMigrationsHistory_Users", o => new UsersDbContext(o));
        _bookingsFactory = new TestDbContextFactory<BookingsDbContext>(connectionString, "__EFMigrationsHistory_Bookings", o => new BookingsDbContext(o));

        Schedule = new ScheduleService(_scheduleFactory, LoggerFactory.CreateLogger<ScheduleService>());
        Classrooms = new ClassroomService(classroomsFactory, Schedule, LoggerFactory.CreateLogger<ClassroomService>());
        Users = new UserService(usersFactory, LoggerFactory.CreateLogger<UserService>(), new PasswordHasher<UserEntity>());
        Bookings = new BookingService(_bookingsFactory, Schedule, Schedule, Schedule, Classrooms, Users, LoggerFactory.CreateLogger<BookingService>());
    }

    public async Task MigrateBookingsAsync(string? targetMigration) { await using var ctx = _bookingsFactory.CreateDbContext(); ctx.GetService<IMigrator>().Migrate(targetMigration); }
    public async Task MigrateScheduleAsync(string? targetMigration) { await using var ctx = _scheduleFactory.CreateDbContext(); ctx.GetService<IMigrator>().Migrate(targetMigration); }

    public async Task<IReadOnlyList<string>> GetConstraintNamesAsync()
    {
        await using var context = _bookingsFactory.CreateDbContext();
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        // Fetch FKs, Exclusion constraints, and our custom trigger
        command.CommandText =
    "SELECT conname FROM pg_constraint WHERE connamespace = 'public'::regnamespace " +
    "UNION SELECT tgname FROM pg_trigger WHERE tgname = 'TR_ScheduleSlots_BookingMatch';";
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) names.Add(reader.GetString(0));
        return names;
    }

    public ScheduleService Schedule { get; }
    public ClassroomService Classrooms { get; }
    public UserService Users { get; }
    public BookingService Bookings { get; }
    public CapturingLoggerProvider Provider { get; }
    public LoggerFactory LoggerFactory { get; }

    public bool HasLog(LogLevel level, string operation, string result, string? errorCode = null) =>
        Provider.Entries.Any(entry => entry.Level == level && GetString(entry.State, "Operation") == operation && GetString(entry.State, "Result") == result && (errorCode is null || GetString(entry.State, "ErrorCode") == errorCode));

    public async Task ExecuteSqlAsync(string sql) { await using var ctx = _bookingsFactory.CreateDbContext(); await ctx.Database.ExecuteSqlRawAsync(sql); }

    public void Dispose()
    {
        PostgresTestServer.DropDatabase(_databaseName);
        LoggerFactory.Dispose();
    }

    private static string? GetString(IReadOnlyDictionary<string, object?> state, string key) => state.TryGetValue(key, out var value) ? value as string : null;

    private sealed class TestDbContextFactory<TContext> : IDbContextFactory<TContext> where TContext : DbContext
    {
        private readonly DbContextOptions<TContext> _options;
        private readonly Func<DbContextOptions<TContext>, TContext> _creator;
        public TestDbContextFactory(string cs, string history, Func<DbContextOptions<TContext>, TContext> creator)
        {
            _creator = creator;
            _options = new DbContextOptionsBuilder<TContext>().UseNpgsql(cs, npgsql => npgsql.MigrationsHistoryTable(history)).Options;
            using var ctx = creator(_options); ctx.Database.Migrate();
        }
        public TContext CreateDbContext() => _creator(_options);
    }
}
