using ClassroomBooking.Contracts;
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
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context, RoomId);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CancelBookingAsync(booking.Id, TeacherId, isAdmin: false));

        Assert.Equal(ErrorCodes.Forbidden, exception.ErrorCode);
        Assert.True(context.HasLog(LogLevel.Warning, "CancelBooking", "Rejected", ErrorCodes.Forbidden));
    }

    [Fact]
    public async Task ApproveBooking_WhenAlreadyApproved_ThrowsInvalidBookingStatus()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context, RoomId);
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId)));

        Assert.Equal(ErrorCodes.InvalidBookingStatus, exception.ErrorCode);
    }

    [Fact]
    public async Task GetBookingAsync_WhenBookingMissing_ThrowsBookingNotFound()
    {
        using var context = new IntegrationTestContext();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.GetBookingAsync(Guid.NewGuid()));

        Assert.Equal(ErrorCodes.BookingNotFound, exception.ErrorCode);
    }

    [Fact]
    public async Task RejectBooking_WhenPending_SetsRejectedAndLogsSuccess()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context, RoomId);

        var rejected = await context.Bookings.RejectBookingAsync(new RejectBookingRequest(booking.Id, AdminId));
        var stored = await context.Bookings.GetBookingAsync(booking.Id);

        Assert.Equal(BookingStatuses.Rejected, rejected.Status);
        Assert.Equal(BookingStatuses.Rejected, stored.Status);
        Assert.True(context.HasLog(LogLevel.Information, "RejectBooking", "Success"));
    }

    [Fact]
    public async Task CreateBooking_WhenClassroomInMaintenance_ThrowsClassroomUnavailable()
    {
        using var context = new IntegrationTestContext();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            CreateBookingAsync(context, MaintenanceRoomId));

        Assert.Equal(ErrorCodes.ClassroomUnavailable, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateBooking_WhenUserUnknown_ThrowsUserNotFound()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(Guid.NewGuid(), RoomId, start, start.AddHours(1), "Занятие")));

        Assert.Equal(ErrorCodes.UserNotFound, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateBooking_WithEmptyPurpose_ThrowsInvalidRequest()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "   ")));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task GetUserBookingsAsync_ReturnsOnlyOwnBookings()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context, RoomId);

        var own = await context.Bookings.GetUserBookingsAsync(StudentId);
        var other = await context.Bookings.GetUserBookingsAsync(TeacherId);

        Assert.Contains(own, item => item.Id == booking.Id);
        Assert.Empty(other);
    }

    [Fact]
    public async Task ReleaseSlotAsync_WhenCalledTwice_ReturnsSuccess()
    {
        using var context = new IntegrationTestContext();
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
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(3);
        var end = start.AddHours(1);
        var first = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, end, "Первое занятие"));
        var second = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, end, "Второе занятие"));

        var attempts = new[] { first.Id, second.Id }.Select(id => Task.Run(async () =>
        {
            try
            {
                await context.Schedule.ReserveSlotAsync(new ReserveSlotRequest(id, RoomId, start, end));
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

    [Fact]
    public async Task CancelBooking_WhenApprovedByOwner_ThrowsInvalidBookingStatus()
    {
        using var context = new IntegrationTestContext();

        var booking = await CreateBookingAsync(context, RoomId);
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CancelBookingAsync(booking.Id, StudentId, isAdmin: false));

        Assert.Equal(ErrorCodes.InvalidBookingStatus, exception.ErrorCode);
        Assert.True(context.HasLog(LogLevel.Warning, "CancelBooking", "Rejected", ErrorCodes.InvalidBookingStatus));
    }

    [Fact]
    public async Task ApproveBooking_WhenClassroomBecameMaintenance_ThrowsClassroomUnavailable()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context, RoomId);
        await context.Classrooms.SetClassroomStatusAsync(RoomId, ClassroomStatuses.Maintenance);
        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId)));
        Assert.Equal(ErrorCodes.ClassroomUnavailable, exception.ErrorCode);
        Assert.True(context.HasLog(LogLevel.Warning, "ApproveBooking", "Rejected", ErrorCodes.ClassroomUnavailable));
    }

    private static Task<BookingDto> CreateBookingAsync(IntegrationTestContext context, Guid classroomId)
    {
        var start = DateTime.UtcNow.AddHours(1);
        return context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, classroomId, start, start.AddHours(1), "Занятие"));
    }
}
