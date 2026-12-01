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

public class BookingRulesIntegrationTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid MaintenanceRoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid TeacherId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    [Fact]
    public async Task CancelBooking_WhenNotOwner_ThrowsForbidden()
    {
        using var context = new TestContext();
        var booking = await CreateBookingAsync(context, RoomId);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CancelBookingAsync(booking.Id, TeacherId, isAdmin: false));

        Assert.Equal(ErrorCodes.Forbidden, exception.ErrorCode);
        Assert.True(HasLog(context, LogLevel.Warning, "CancelBooking", "Rejected", ErrorCodes.Forbidden));
    }

    [Fact]
    public async Task ApproveBooking_WhenAlreadyApproved_ThrowsInvalidBookingStatus()
    {
        using var context = new TestContext();
        var booking = await CreateBookingAsync(context, RoomId);
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId)));

        Assert.Equal(ErrorCodes.InvalidBookingStatus, exception.ErrorCode);
    }

    [Fact]
    public async Task GetBookingAsync_WhenBookingMissing_ThrowsBookingNotFound()
    {
        using var context = new TestContext();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.GetBookingAsync(Guid.NewGuid()));

        Assert.Equal(ErrorCodes.BookingNotFound, exception.ErrorCode);
    }

    [Fact]
    public async Task RejectBooking_WhenPending_SetsRejectedAndLogsSuccess()
    {
        using var context = new TestContext();
        var booking = await CreateBookingAsync(context, RoomId);

        var rejected = await context.Bookings.RejectBookingAsync(new RejectBookingRequest(booking.Id, AdminId));

        Assert.Equal(BookingStatuses.Rejected, rejected.Status);
        Assert.True(HasLog(context, LogLevel.Information, "RejectBooking", "Success"));
    }

    [Fact]
    public async Task CreateBooking_WhenClassroomInMaintenance_ThrowsClassroomUnavailable()
    {
        using var context = new TestContext();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            CreateBookingAsync(context, MaintenanceRoomId));

        Assert.Equal(ErrorCodes.ClassroomUnavailable, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateBooking_WhenUserUnknown_ThrowsUserNotFound()
    {
        using var context = new TestContext();
        var start = DateTime.UtcNow.AddHours(1);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(Guid.NewGuid(), RoomId, start, start.AddHours(1), "Занятие")));

        Assert.Equal(ErrorCodes.UserNotFound, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateBooking_WithEmptyPurpose_ThrowsInvalidRequest()
    {
        using var context = new TestContext();
        var start = DateTime.UtcNow.AddHours(1);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "   ")));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task ReleaseSlotAsync_WhenCalledTwice_ReturnsSuccess()
    {
        using var context = new TestContext();
        var booking = await CreateBookingAsync(context, RoomId);
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));

        var request = new ReleaseSlotRequest(booking.Id, RoomId, booking.StartTime, booking.EndTime);
        var first = await context.Schedule.ReleaseSlotAsync(request);
        var second = await context.Schedule.ReleaseSlotAsync(request);

        Assert.True(first.Success);
        Assert.True(second.Success);
    }

    [Fact]
    public async Task ReserveSlotAsync_WhenParallelRequests_OnlyOneReservationSucceeds()
    {
        using var context = new TestContext();
        var start = DateTime.UtcNow.AddHours(3);
        var end = start.AddHours(1);

        var attempts = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            try
            {
                await context.Schedule.ReserveSlotAsync(
                    new ReserveSlotRequest(Guid.NewGuid(), RoomId, start, end));
                return true;
            }
            catch (ContractOperationException)
            {
                return false;
            }
        })).ToArray();

        var results = await Task.WhenAll(attempts);

        Assert.Equal(1, results.Count(success => success));
    }

    private static Task<BookingDto> CreateBookingAsync(TestContext context, Guid classroomId)
    {
        var start = DateTime.UtcNow.AddHours(1);
        return context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, classroomId, start, start.AddHours(1), "Занятие"));
    }

    private static bool HasLog(
        TestContext context,
        LogLevel level,
        string operation,
        string result,
        string? errorCode = null)
    {
        return context.Provider.Entries.Any(entry =>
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

        public TestContext()
        {
            Provider = new CapturingLoggerProvider();
            LoggerFactory = new LoggerFactory();
            LoggerFactory.AddProvider(Provider);

            Schedule = new ScheduleService(LoggerFactory.CreateLogger<ScheduleService>());

            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            var options = new DbContextOptionsBuilder<ClassroomsDbContext>()
                .UseSqlite(_connection)
                .Options;
            using (var context = new ClassroomsDbContext(options))
            {
                context.Database.Migrate();
            }
            var factory = new SharedConnectionFactory(options);
            Classrooms = new ClassroomService(factory, LoggerFactory.CreateLogger<ClassroomService>());
            Users = new UserService(LoggerFactory.CreateLogger<UserService>());
            Bookings = new BookingService(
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
