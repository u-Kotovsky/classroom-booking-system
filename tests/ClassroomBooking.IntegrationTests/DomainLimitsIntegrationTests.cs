using ClassroomBooking.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class DomainLimitsIntegrationTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    [Fact]
    public async Task CreateBooking_WhenIntervalFullyPast_ThrowsBookingExpired()
    {
        using var context = new IntegrationTestContext();
        var end = DateTime.UtcNow.AddMinutes(-1);
        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(StudentId, RoomId, end.AddMinutes(-3), end, "Занятие")));
        Assert.Equal(ErrorCodes.BookingExpired, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateBooking_WhenTooLongOrTooFar_ThrowsInvalidRequest()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var tooLong = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(5), "Занятие")));
        var tooFar = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.CreateBookingAsync(
                new CreateBookingRequest(StudentId, RoomId, start.AddDays(31), start.AddDays(31).AddHours(1), "Занятие")));
        Assert.Equal(ErrorCodes.InvalidRequest, tooLong.ErrorCode);
        Assert.Equal(ErrorCodes.InvalidRequest, tooFar.ErrorCode);
    }

    [Fact]
    public async Task ApproveBooking_WhenExpired_CancelsBookingAndThrows()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Занятие"));
        await context.ExecuteSqlAsync(
            $"UPDATE \"Bookings\" SET \"StartTime\" = {IntegrationTestContext.DbTime(DateTime.UtcNow.AddHours(-3))}, " +
            $"\"EndTime\" = {IntegrationTestContext.DbTime(DateTime.UtcNow.AddHours(-2))} " +
            $"WHERE \"Id\" = {IntegrationTestContext.DbGuid(booking.Id)}");

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId)));
        Assert.Equal(ErrorCodes.BookingExpired, exception.ErrorCode);
        Assert.Equal(BookingStatuses.Cancelled,
            (await context.Bookings.GetBookingAsync(booking.Id)).Status);
        Assert.Empty(await context.Schedule.GetClassroomSlotsAsync(RoomId));
    }

    [Fact]
    public async Task SetMaintenance_WithOnlyPastBookings_Succeeds()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Занятие"));
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));
        var pastStart = DateTime.UtcNow.AddHours(-3);
        var pastEnd = DateTime.UtcNow.AddHours(-2);
        await context.ExecuteSqlAsync(
            $"UPDATE \"Bookings\" SET \"StartTime\" = {IntegrationTestContext.DbTime(pastStart)}, " +
            $"\"EndTime\" = {IntegrationTestContext.DbTime(pastEnd)} " +
            $"WHERE \"Id\" = {IntegrationTestContext.DbGuid(booking.Id)}");
        await context.ExecuteSqlAsync(
            $"UPDATE \"ScheduleSlots\" SET \"StartTime\" = {IntegrationTestContext.DbTime(pastStart)}, " +
            $"\"EndTime\" = {IntegrationTestContext.DbTime(pastEnd)} " +
            $"WHERE \"BookingId\" = {IntegrationTestContext.DbGuid(booking.Id)}");

        var updated = await context.Classrooms.SetClassroomStatusAsync(RoomId, ClassroomStatuses.Maintenance);
        Assert.Equal(ClassroomStatuses.Maintenance, updated.Status);
    }

    [Fact]
    public async Task SetMaintenance_WithFutureBooking_ThrowsClassroomUnavailable()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Занятие"));
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Classrooms.SetClassroomStatusAsync(RoomId, ClassroomStatuses.Maintenance));
        Assert.Equal(ErrorCodes.ClassroomUnavailable, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateClassroom_WithDuplicateNameInBuilding_ThrowsAlreadyExists()
    {
        using var context = new IntegrationTestContext();
        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Classrooms.CreateClassroomAsync(
                new CreateClassroomRequest("  а-101 ", " Корпус   А ", 10, "Лекционная")));
        Assert.Equal(ErrorCodes.ClassroomAlreadyExists, exception.ErrorCode);
    }

    [Fact]
    public async Task GetClassroomSlots_WithInvalidRange_Throws()
    {
        using var context = new IntegrationTestContext();
        var now = DateTime.UtcNow;
        var halfOpen = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Schedule.GetClassroomSlotsAsync(RoomId, now, null));
        var inverted = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Schedule.GetClassroomSlotsAsync(RoomId, now, now.AddHours(-1)));
        Assert.Equal(ErrorCodes.InvalidRequest, halfOpen.ErrorCode);
        Assert.Equal(ErrorCodes.InvalidTimeInterval, inverted.ErrorCode);
    }

    [Fact]
    public async Task ReferentialIntegrity_OrphanInsertAndParentDelete_AreRejected()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Занятие"));

        await Assert.ThrowsAsync<PostgresException>(() => context.ExecuteSqlAsync(
            "INSERT INTO \"Bookings\" (\"Id\", \"UserId\", \"ClassroomId\", \"StartTime\", \"EndTime\", \"Purpose\", \"Status\", \"Version\") VALUES (" +
            $"{IntegrationTestContext.DbGuid(Guid.NewGuid())}, {IntegrationTestContext.DbGuid(Guid.NewGuid())}, {IntegrationTestContext.DbGuid(RoomId)}, " +
            $"{IntegrationTestContext.DbTime(start)}, {IntegrationTestContext.DbTime(start.AddHours(1))}, 'Сирота', 'Pending', 0)"));
        await Assert.ThrowsAsync<PostgresException>(() => context.ExecuteSqlAsync(
            $"DELETE FROM \"Users\" WHERE \"Id\" = {IntegrationTestContext.DbGuid(StudentId)}"));
        await Assert.ThrowsAsync<PostgresException>(() => context.ExecuteSqlAsync(
            $"DELETE FROM \"Classrooms\" WHERE \"Id\" = {IntegrationTestContext.DbGuid(RoomId)}"));
    }
}
