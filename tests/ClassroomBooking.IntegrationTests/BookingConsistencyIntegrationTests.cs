using ClassroomBooking.Contracts;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class BookingConsistencyIntegrationTests
{
    private const string FailBookingUpdate = """
    CREATE OR REPLACE FUNCTION fail_booking_update() RETURNS trigger AS $$
    BEGIN RAISE EXCEPTION 'forced failure'; END;
    $$ LANGUAGE plpgsql;
    CREATE TRIGGER bookings_fail_update BEFORE UPDATE ON "Bookings"
    FOR EACH ROW EXECUTE FUNCTION fail_booking_update();
    """;

    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    [Fact]
    public async Task ApproveBooking_WhenCancelledBeforeStart_DoesNotChangeState()
    {
        using var context = new IntegrationTestContext();

        var booking = await CreateBookingAsync(context);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            context.Bookings.ApproveBookingAsync(
                new ApproveBookingRequest(booking.Id, AdminId),
                cancellation.Token));

        var stored = await context.Bookings.GetBookingAsync(booking.Id);

        Assert.Equal(BookingStatuses.Pending, stored.Status);

        var availability = await context.Schedule.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(RoomId, booking.StartTime, booking.EndTime));

        Assert.True(availability.IsAvailable);
    }

    [Fact]
    public async Task CancelBooking_WhenSlotMissing_CancelsBookingAndKeepsIntervalFree()
    {
        using var context = new IntegrationTestContext();

        var booking = await CreateBookingAsync(context);

        await context.Bookings.ApproveBookingAsync(
            new ApproveBookingRequest(booking.Id, AdminId));

        await context.ExecuteSqlAsync(
            $"DELETE FROM \"ScheduleSlots\" WHERE \"BookingId\" = '{booking.Id}'");

        var cancelled = await context.Bookings.CancelBookingAsync(
            booking.Id,
            AdminId,
            isAdmin: true);

        Assert.Equal(BookingStatuses.Cancelled, cancelled.Status);

        var availability = await context.Schedule.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(RoomId, booking.StartTime, booking.EndTime));

        Assert.True(availability.IsAvailable);
    }

    [Fact]
    public async Task ReleaseSlotAsync_WhenSlotMissing_ReturnsSuccess()
    {
        using var context = new IntegrationTestContext();

        var booking = await CreateBookingAsync(context);

        await context.Bookings.ApproveBookingAsync(
            new ApproveBookingRequest(booking.Id, AdminId));

        await context.ExecuteSqlAsync(
            $"DELETE FROM \"ScheduleSlots\" WHERE \"BookingId\" = '{booking.Id}'");

        var result = await context.Schedule.ReleaseSlotAsync(
            new ReleaseSlotRequest(booking.Id, RoomId, booking.StartTime, booking.EndTime));

        Assert.True(result.Success);
    }

    [Fact]
    public async Task CancelBooking_WhenSlotMismatch_ReconcilesSlotAndCancelsBooking()
    {
        using var context = new IntegrationTestContext();

        var booking = await CreateBookingAsync(context);

        await context.Bookings.ApproveBookingAsync(
            new ApproveBookingRequest(booking.Id, AdminId));

        var otherClassroomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c40"); // А-205
        await context.ExecuteSqlAsync(
    $"UPDATE \"Bookings\" SET \"ClassroomId\" = {IntegrationTestContext.DbGuid(otherClassroomId)} " +
    $"WHERE \"Id\" = {IntegrationTestContext.DbGuid(booking.Id)}");

        var cancelled = await context.Bookings.CancelBookingAsync(
            booking.Id,
            AdminId,
            isAdmin: true);

        Assert.Equal(BookingStatuses.Cancelled, cancelled.Status);

        var availability = await context.Schedule.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(RoomId, booking.StartTime, booking.EndTime));

        Assert.True(availability.IsAvailable);
    }

    [Fact]
    public async Task ApproveBooking_WhenStatusSaveFails_RollsBackReservation()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context);
        await context.ExecuteSqlAsync(FailBookingUpdate);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId)));

        Assert.Equal(ErrorCodes.InternalError, exception.ErrorCode);
        var stored = await context.Bookings.GetBookingAsync(booking.Id);
        Assert.Equal(BookingStatuses.Pending, stored.Status);
        var availability = await context.Schedule.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(RoomId, booking.StartTime, booking.EndTime));
        Assert.True(availability.IsAvailable);
    }

    [Fact]
    public async Task CancelBooking_WhenStatusSaveFails_RollsBackRelease()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context);
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));
        await context.ExecuteSqlAsync(FailBookingUpdate);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CancelBookingAsync(booking.Id, AdminId, isAdmin: true));

        Assert.Equal(ErrorCodes.InternalError, exception.ErrorCode);
        var stored = await context.Bookings.GetBookingAsync(booking.Id);
        Assert.Equal(BookingStatuses.Approved, stored.Status);
        var availability = await context.Schedule.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(RoomId, booking.StartTime, booking.EndTime));
        Assert.False(availability.IsAvailable);
    }

    [Fact]
    public async Task ApproveBooking_WhenActorIsNotAdmin_ThrowsForbidden()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, StudentId)));

        Assert.Equal(ErrorCodes.Forbidden, exception.ErrorCode);
    }

    [Fact]
    public async Task RejectBooking_WhenAdminIdEmpty_ThrowsInvalidRequest()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.RejectBookingAsync(new RejectBookingRequest(booking.Id, Guid.Empty)));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task ApproveBooking_WhenAdminUnknown_ThrowsUserNotFound()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, Guid.NewGuid())));

        Assert.Equal(ErrorCodes.UserNotFound, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateBooking_WithLocalTimeKind_StoresUtcInstant()
    {
        using var context = new IntegrationTestContext();
        var expectedStart = ContractTime.ToUtc(DateTime.UtcNow.AddHours(2));
        var localStart = expectedStart.ToLocalTime();

        var created = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, localStart, localStart.AddHours(1), "Занятие"));
        var stored = await context.Bookings.GetBookingAsync(created.Id);

        Assert.Equal(DateTimeKind.Utc, stored.StartTime.Kind);
        Assert.Equal(expectedStart, stored.StartTime, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task CreateBooking_WithTooLongPurpose_ThrowsInvalidRequest()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), new string('я', 257))));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task ReleaseSlotAsync_WhenClassroomMismatch_ReturnsSlotNotReserved()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateBookingAsync(context);
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));

        var result = await context.Schedule.ReleaseSlotAsync(
            new ReleaseSlotRequest(booking.Id, Guid.NewGuid(), booking.StartTime, booking.EndTime));

        Assert.False(result.Success);
        Assert.Equal(ErrorCodes.SlotNotReserved, result.ErrorCode);
    }

    private static Task<BookingDto> CreateBookingAsync(IntegrationTestContext context)
    {
        var start = DateTime.UtcNow.AddHours(1);
        return context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Занятие"));
    }
}
