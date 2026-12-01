using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClassroomBooking.Bookings;
using ClassroomBooking.Classrooms;
using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Contracts;
using ClassroomBooking.Schedule;
using ClassroomBooking.Users;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class BookingScheduleIntegrationTests
{
    private static readonly Guid ClassroomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    [Fact]
    public async Task CreateBooking_WhenSlotFree_ReturnsPendingAndLogsSuccess()
    {
        using var context = CreateContext();

        var request = new CreateBookingRequest(
            StudentId,
            ClassroomId,
            DateTime.UtcNow,
            DateTime.UtcNow.AddHours(1),
            "Учебное занятие");

        var booking = await context.BookingService.CreateBookingAsync(request);

        Assert.Equal("Pending", booking.Status);
        Assert.True(HasLog(context.Provider, LogLevel.Information, "CreateBooking", "Success"));
    }

    [Fact]
    public async Task CreateBooking_WhenSlotBusy_ReturnsScheduleConflictAndLogsWarning()
    {
        using var context = CreateContext();

        var startTime = DateTime.UtcNow;
        var endTime = startTime.AddHours(1);

        var firstBooking = await context.BookingService.CreateBookingAsync(
            new CreateBookingRequest(StudentId, ClassroomId, startTime, endTime, "Первое занятие"));

        await context.BookingService.ApproveBookingAsync(
            new ApproveBookingRequest(firstBooking.Id, AdminId));

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.BookingService.CreateBookingAsync(
                new CreateBookingRequest(
                    StudentId,
                    ClassroomId,
                    startTime.AddMinutes(30),
                    endTime.AddMinutes(30),
                    "Второе занятие")));

        Assert.Equal("SCHEDULE_CONFLICT", exception.ErrorCode);
        Assert.True(HasLog(context.Provider, LogLevel.Warning, "CheckAvailability", "Rejected", "SCHEDULE_CONFLICT"));
        Assert.True(HasLog(context.Provider, LogLevel.Warning, "CreateBooking", "Rejected", "SCHEDULE_CONFLICT"));
    }

    [Fact]
    public async Task ApproveBooking_ReservesSlotAndChangesStatusToApproved()
    {
        using var context = CreateContext();

        var booking = await context.BookingService.CreateBookingAsync(
            new CreateBookingRequest(
                StudentId,
                ClassroomId,
                DateTime.UtcNow,
                DateTime.UtcNow.AddHours(1),
                "Лабораторная работа"));

        var approved = await context.BookingService.ApproveBookingAsync(
            new ApproveBookingRequest(booking.Id, AdminId));

        Assert.Equal("Approved", approved.Status);
        Assert.True(HasLog(context.Provider, LogLevel.Information, "ReserveSlot", "Success"));
        Assert.True(HasLog(context.Provider, LogLevel.Information, "ApproveBooking", "Success"));
    }

    [Fact]
    public async Task CancelBooking_ReleasesSlotAndChangesStatusToCancelled()
    {
        using var context = CreateContext();

        var startTime = DateTime.UtcNow;
        var endTime = startTime.AddHours(1);

        var booking = await context.BookingService.CreateBookingAsync(
            new CreateBookingRequest(StudentId, ClassroomId, startTime, endTime, "Семинар"));

        await context.BookingService.ApproveBookingAsync(
            new ApproveBookingRequest(booking.Id, AdminId));

        var cancelled = await context.BookingService.CancelBookingAsync(
            booking.Id,
            booking.UserId,
            isAdmin: false);

        var availability = await context.ScheduleService.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(ClassroomId, startTime, endTime));

        Assert.Equal("Cancelled", cancelled.Status);
        Assert.True(availability.IsAvailable);
        Assert.True(HasLog(context.Provider, LogLevel.Information, "ReleaseSlot", "Success"));
        Assert.True(HasLog(context.Provider, LogLevel.Information, "CancelBooking", "Success"));
    }

    private static TestContext CreateContext()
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

        return new TestContext(
            scheduleService,
            classroomService,
            userService,
            bookingService,
            provider,
            loggerFactory,
            connection);
    }

    private static bool HasLog(
        CapturingLoggerProvider provider,
        LogLevel level,
        string operation,
        string result,
        string? errorCode = null)
    {
        return provider.Entries.Any(entry =>
            entry.Level == level &&
            GetString(entry.State, "Operation") == operation &&
            GetString(entry.State, "Result") == result &&
            (errorCode is null || GetString(entry.State, "ErrorCode") == errorCode));
    }

    private static string? GetString(IReadOnlyDictionary<string, object?> state, string key)
    {
        return state.TryGetValue(key, out var value) ? value as string : null;
    }

    private sealed class TestContext : IDisposable
    {
        private readonly SqliteConnection _connection;

        public TestContext(
            ScheduleService scheduleService,
            ClassroomService classroomService,
            UserService userService,
            BookingService bookingService,
            CapturingLoggerProvider provider,
            LoggerFactory loggerFactory,
            SqliteConnection connection)
        {
            ScheduleService = scheduleService;
            ClassroomService = classroomService;
            UserService = userService;
            BookingService = bookingService;
            Provider = provider;
            LoggerFactory = loggerFactory;
            _connection = connection;
        }

        public ScheduleService ScheduleService { get; }

        public ClassroomService ClassroomService { get; }

        public UserService UserService { get; }

        public BookingService BookingService { get; }

        public CapturingLoggerProvider Provider { get; }

        public LoggerFactory LoggerFactory { get; }

        public void Dispose()
        {
            LoggerFactory.Dispose();
            _connection.Dispose();
        }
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
