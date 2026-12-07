using ClassroomBooking.Bookings;
using ClassroomBooking.Bookings.Data;
using ClassroomBooking.Classrooms;
using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Schedule;
using ClassroomBooking.Schedule.Data;
using ClassroomBooking.Users;
using ClassroomBooking.Users.Data;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClassroomBooking.IntegrationTests;

internal sealed class IntegrationTestContext : IDisposable
{
    private readonly SqliteTestDatabase<ScheduleDbContext> _scheduleDatabase;
    private readonly SqliteTestDatabase<ClassroomsDbContext> _classroomsDatabase;
    private readonly SqliteTestDatabase<UsersDbContext> _usersDatabase;
    private readonly SqliteTestDatabase<BookingsDbContext> _bookingsDatabase;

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

        _scheduleDatabase = SqliteTestDatabase<ScheduleDbContext>.Create(options => new ScheduleDbContext(options));
        _classroomsDatabase = SqliteTestDatabase<ClassroomsDbContext>.Create(options => new ClassroomsDbContext(options));
        _usersDatabase = SqliteTestDatabase<UsersDbContext>.Create(options => new UsersDbContext(options));
        _bookingsDatabase = SqliteTestDatabase<BookingsDbContext>.Create(options => new BookingsDbContext(options));

        Schedule = new ScheduleService(_scheduleDatabase.Factory, LoggerFactory.CreateLogger<ScheduleService>());
        Classrooms = new ClassroomService(_classroomsDatabase.Factory, LoggerFactory.CreateLogger<ClassroomService>());
        Users = new UserService(_usersDatabase.Factory, LoggerFactory.CreateLogger<UserService>(), new PasswordHasher<UserEntity>());
        Bookings = new BookingService(
            _bookingsDatabase.Factory,
            Schedule,
            Schedule,
            Schedule,
            Classrooms,
            Users,
            LoggerFactory.CreateLogger<BookingService>());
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

    public async Task ExecuteBookingsSqlAsync(string sql)
    {
        await using var context = await _bookingsDatabase.Factory.CreateDbContextAsync();
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    public void Dispose()
    {
        _bookingsDatabase.Dispose();
        _usersDatabase.Dispose();
        _classroomsDatabase.Dispose();
        _scheduleDatabase.Dispose();
        LoggerFactory.Dispose();
    }

    private static string? GetString(IReadOnlyDictionary<string, object?> state, string key)
    {
        return state.TryGetValue(key, out var value) ? value as string : null;
    }
}
