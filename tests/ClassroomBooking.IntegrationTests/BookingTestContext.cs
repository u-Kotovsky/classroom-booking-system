using ClassroomBooking.Bookings;
using ClassroomBooking.Classrooms;
using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Schedule;
using ClassroomBooking.Users;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClassroomBooking.IntegrationTests;

internal sealed class BookingTestContext : IDisposable
{
    public static readonly Guid ClassroomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    public static readonly Guid MaintenanceClassroomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42");
    public static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    public static readonly Guid TeacherId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    public static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private readonly LoggerFactory _loggerFactory;
    private readonly SqliteConnection _connection;

    private BookingTestContext(
        ScheduleService scheduleService,
        BookingService bookingService,
        CapturingLoggerProvider provider,
        LoggerFactory loggerFactory,
        SqliteConnection connection)
    {
        ScheduleService = scheduleService;
        BookingService = bookingService;
        Provider = provider;
        _loggerFactory = loggerFactory;
        _connection = connection;
    }

    public ScheduleService ScheduleService { get; }
    public BookingService BookingService { get; }
    public CapturingLoggerProvider Provider { get; }

    public static BookingTestContext Create()
    {
        var provider = new CapturingLoggerProvider();
        var loggerFactory = new LoggerFactory();
        loggerFactory.AddProvider(provider);
        var scheduleService = new ScheduleService(loggerFactory.CreateLogger<ScheduleService>());

        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<ClassroomsDbContext>()
            .UseSqlite(connection)
            .Options;
        using (var context = new ClassroomsDbContext(options))
        {
            context.Database.Migrate();
        }
        var factory = new SharedConnectionFactory(options);
        var classroomService = new ClassroomService(factory, loggerFactory.CreateLogger<ClassroomService>());

        var userService = new UserService(loggerFactory.CreateLogger<UserService>());
        var bookingService = new BookingService(
            scheduleService,
            scheduleService,
            scheduleService,
            classroomService,
            userService,
            loggerFactory.CreateLogger<BookingService>());

        return new BookingTestContext(scheduleService, bookingService, provider, loggerFactory, connection);
    }

    public void Dispose()
    {
        _loggerFactory.Dispose();
        _connection.Dispose();
    }

    private sealed class SharedConnectionFactory : IDbContextFactory<ClassroomsDbContext>
    {
        private readonly DbContextOptions<ClassroomsDbContext> _options;
        public SharedConnectionFactory(DbContextOptions<ClassroomsDbContext> options)
        {
            _options = options;
        }
        public ClassroomsDbContext CreateDbContext() => new(_options);
    }
}
