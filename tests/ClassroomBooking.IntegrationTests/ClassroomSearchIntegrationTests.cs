using ClassroomBooking.Contracts;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class ClassroomSearchIntegrationTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid MaintenanceRoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    [Fact]
    public async Task GetClassrooms_WithTimeRange_ExcludesBookedRoom()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var end = start.AddHours(1);
        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, end, "Занятие"));
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));

        var busy = await context.Classrooms.GetClassroomsAsync(
            new ClassroomFilter(StartTime: start.AddMinutes(30), EndTime: end));
        Assert.DoesNotContain(busy, room => room.Id == RoomId);

        var free = await context.Classrooms.GetClassroomsAsync(
            new ClassroomFilter(StartTime: end, EndTime: end.AddHours(1)));
        Assert.Contains(free, room => room.Id == RoomId);
    }

    [Fact]
    public async Task GetClassrooms_WithTimeRange_ExcludesUnavailableRooms()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(1);
        var rooms = await context.Classrooms.GetClassroomsAsync(
            new ClassroomFilter(StartTime: start, EndTime: start.AddHours(1)));
        Assert.DoesNotContain(rooms, room => room.Id == MaintenanceRoomId);
        Assert.All(rooms, room => Assert.Equal(ClassroomStatuses.Available, room.Status));
    }

    [Fact]
    public async Task GetClassrooms_EquipmentFilter_CombinesWithTimeRange()
    {
        using var context = new IntegrationTestContext();
        await context.Classrooms.UpdateClassroomAsync(RoomId,
            new UpdateClassroomRequest("А-101", "Корпус А", 30, "Лекционная", "Проектор, HDMI"));
        var start = DateTime.UtcNow.AddHours(2);
        var rooms = await context.Classrooms.GetClassroomsAsync(
            new ClassroomFilter(Equipment: "HDMI", StartTime: start, EndTime: start.AddHours(1)));
        Assert.Equal(RoomId, Assert.Single(rooms).Id);
    }

    [Fact]
    public async Task GetClassrooms_WithHalfOpenRange_ThrowsInvalidRequest()
    {
        using var context = new IntegrationTestContext();
        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            context.Classrooms.GetClassroomsAsync(new ClassroomFilter(StartTime: DateTime.UtcNow)));
        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }
}
