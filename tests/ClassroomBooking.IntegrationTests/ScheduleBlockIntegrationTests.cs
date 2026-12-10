using ClassroomBooking.Contracts;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class ScheduleBlockIntegrationTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    [Fact]
    public async Task BlockSlot_BlocksSearchAvailabilityAndBooking()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var end = start.AddHours(1);
        var block = await context.Schedule.BlockSlotAsync(new BlockSlotRequest(RoomId, start, end));
        Assert.Equal(SlotStatuses.Blocked, block.Status);

        var rooms = await context.Classrooms.GetClassroomsAsync(
            new ClassroomFilter(StartTime: start, EndTime: end));
        Assert.DoesNotContain(rooms, room => room.Id == RoomId);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(StudentId, RoomId, start, end, "Занятие")));
        Assert.Equal(ErrorCodes.ScheduleConflict, exception.ErrorCode);
    }

    [Fact]
    public async Task UnblockSlot_RestoresAvailability_AndIsIdempotent()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var end = start.AddHours(1);
        var block = await context.Schedule.BlockSlotAsync(new BlockSlotRequest(RoomId, start, end));

        await context.Schedule.UnblockSlotAsync(RoomId, block.Id);
        await context.Schedule.UnblockSlotAsync(RoomId, block.Id);

        var availability = await context.Schedule.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(RoomId, start, end));
        Assert.True(availability.IsAvailable);
    }

    [Fact]
    public async Task BlockSlot_OverApprovedBooking_ThrowsScheduleConflict()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var end = start.AddHours(1);
        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, end, "Занятие"));
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Schedule.BlockSlotAsync(new BlockSlotRequest(RoomId, start, end)));
        Assert.Equal(ErrorCodes.ScheduleConflict, exception.ErrorCode);
    }

    [Fact]
    public async Task ApproveBooking_WhenIntervalBlocked_ThrowsSlotAlreadyReserved()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var end = start.AddHours(1);
        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, end, "Занятие"));
        await context.Schedule.BlockSlotAsync(new BlockSlotRequest(RoomId, start, end));

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId)));
        Assert.Equal(ErrorCodes.SlotAlreadyReserved, exception.ErrorCode);
        Assert.Equal(BookingStatuses.Pending,
            (await context.Bookings.GetBookingAsync(booking.Id)).Status);
    }
}
