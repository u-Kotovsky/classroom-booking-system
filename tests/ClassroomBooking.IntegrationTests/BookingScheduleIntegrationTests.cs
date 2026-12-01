using ClassroomBooking.Contracts;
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
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);

        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, ClassroomId, start, start.AddHours(1), "Учебное занятие"));

        Assert.Equal(BookingStatuses.Pending, booking.Status);
        Assert.True(context.HasLog(LogLevel.Information, "CreateBooking", "Success"));
    }

    [Fact]
    public async Task CreateBooking_WhenSlotBusy_ReturnsScheduleConflictAndLogsWarning()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var end = start.AddHours(1);

        var firstBooking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, ClassroomId, start, end, "Первое занятие"));

        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(firstBooking.Id, AdminId));

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(StudentId, ClassroomId, start.AddMinutes(30), end.AddMinutes(30), "Второе занятие")));

        Assert.Equal(ErrorCodes.ScheduleConflict, exception.ErrorCode);
        Assert.True(context.HasLog(LogLevel.Warning, "CheckAvailability", "Rejected", ErrorCodes.ScheduleConflict));
        Assert.True(context.HasLog(LogLevel.Warning, "CreateBooking", "Rejected", ErrorCodes.ScheduleConflict));
    }

    [Fact]
    public async Task ApproveBooking_ReservesSlotAndChangesStatusToApproved()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);

        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, ClassroomId, start, start.AddHours(1), "Лабораторная работа"));

        var approved = await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));
        var stored = await context.Bookings.GetBookingAsync(booking.Id);

        Assert.Equal(BookingStatuses.Approved, approved.Status);
        Assert.Equal(BookingStatuses.Approved, stored.Status);
        Assert.True(context.HasLog(LogLevel.Information, "ReserveSlot", "Success"));
        Assert.True(context.HasLog(LogLevel.Information, "ApproveBooking", "Success"));
    }

    [Fact]
    public async Task CancelBooking_ReleasesSlotAndChangesStatusToCancelled()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var end = start.AddHours(1);

        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, ClassroomId, start, end, "Семинар"));

        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));

        var cancelled = await context.Bookings.CancelBookingAsync(booking.Id, booking.UserId, isAdmin: false);
        var availability = await context.Schedule.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(ClassroomId, start, end));

        Assert.Equal(BookingStatuses.Cancelled, cancelled.Status);
        Assert.True(availability.IsAvailable);
        Assert.True(context.HasLog(LogLevel.Information, "ReleaseSlot", "Success"));
        Assert.True(context.HasLog(LogLevel.Information, "CancelBooking", "Success"));
    }
}
