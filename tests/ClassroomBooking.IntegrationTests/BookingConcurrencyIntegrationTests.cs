using ClassroomBooking.Contracts;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class BookingConcurrencyIntegrationTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    [Fact]
    public async Task ConcurrentApproveByTwoAdmins_OnlyOneSucceeds()
    {
        using var context = new IntegrationTestContext();

        var secondAdmin = await context.Users.CreateUserAsync(
            new CreateUserRequest(
                "Второй администратор",
                "admin2@edu.local",
                UserRoles.Admin,
                "Admin123!"));

        var booking = await CreateBookingAsync(context);

        var firstTask = Task.Run(() => TryAsync(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId))));

        var secondTask = Task.Run(() => TryAsync(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, secondAdmin.Id))));

        await Task.WhenAll(firstTask, secondTask);

        var firstResult = await firstTask;
        var secondResult = await secondTask;

        Assert.True(firstResult ^ secondResult);

        var stored = await context.Bookings.GetBookingAsync(booking.Id);
        Assert.Equal(BookingStatuses.Approved, stored.Status);

        var slots = await context.Schedule.GetClassroomSlotsAsync(RoomId);
        Assert.Single(slots);
    }

    [Fact]
    public async Task ConcurrentApproveAndReject_OnlyOneSucceeds()
    {
        using var context = new IntegrationTestContext();

        var secondAdmin = await context.Users.CreateUserAsync(
            new CreateUserRequest(
                "Второй администратор",
                "admin2@edu.local",
                UserRoles.Admin,
                "Admin123!"));

        var booking = await CreateBookingAsync(context);

        var approveTask = Task.Run(() => TryAsync(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId))));

        var rejectTask = Task.Run(() => TryAsync(() =>
            context.Bookings.RejectBookingAsync(new RejectBookingRequest(booking.Id, secondAdmin.Id))));

        await Task.WhenAll(approveTask, rejectTask);

        var firstResult = await approveTask;
        var secondResult = await rejectTask;

        Assert.True(firstResult ^ secondResult);

        var stored = await context.Bookings.GetBookingAsync(booking.Id);
        var slots = await context.Schedule.GetClassroomSlotsAsync(RoomId);

        if (stored.Status == BookingStatuses.Approved)
        {
            Assert.Single(slots);
        }
        else
        {
            Assert.Equal(BookingStatuses.Rejected, stored.Status);
            Assert.Empty(slots);
        }
    }

    [Fact]
    public async Task ConcurrentApproveAndCancelByOwner_OnlyOneSucceeds()
    {
        using var context = new IntegrationTestContext();

        var booking = await CreateBookingAsync(context);

        var approveTask = Task.Run(() => TryAsync(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId))));

        var cancelTask = Task.Run(() => TryAsync(() =>
            context.Bookings.CancelBookingAsync(booking.Id, StudentId, isAdmin: false)));

        await Task.WhenAll(approveTask, cancelTask);

        var firstResult = await approveTask;
        var secondResult = await cancelTask;

        Assert.True(firstResult ^ secondResult);

        var stored = await context.Bookings.GetBookingAsync(booking.Id);
        var slots = await context.Schedule.GetClassroomSlotsAsync(RoomId);

        if (stored.Status == BookingStatuses.Approved)
        {
            Assert.Single(slots);
        }
        else
        {
            Assert.Equal(BookingStatuses.Cancelled, stored.Status);
            Assert.Empty(slots);
        }
    }

    [Fact]
    public async Task ConcurrentApproveOfOverlappingBookings_OnlyOneSucceeds()
    {
        using var context = new IntegrationTestContext();

        var start = DateTime.UtcNow.AddHours(1);

        var firstBooking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Первое занятие"));

        var secondBooking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start.AddMinutes(30), start.AddMinutes(90), "Второе занятие"));

        var firstTask = Task.Run(() => TryAsync(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(firstBooking.Id, AdminId))));

        var secondTask = Task.Run(() => TryAsync(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(secondBooking.Id, AdminId))));

        await Task.WhenAll(firstTask, secondTask);

        var firstResult = await firstTask;
        var secondResult = await secondTask;

        Assert.True(firstResult ^ secondResult);

        var storedFirst = await context.Bookings.GetBookingAsync(firstBooking.Id);
        var storedSecond = await context.Bookings.GetBookingAsync(secondBooking.Id);

        var approvedCount = new[] { storedFirst.Status, storedSecond.Status }
            .Count(status => status == BookingStatuses.Approved);

        Assert.Equal(1, approvedCount);

        var slots = await context.Schedule.GetClassroomSlotsAsync(RoomId);
        Assert.Single(slots);
    }

    [Fact]
    public async Task ConcurrentApproveAndSetMaintenance_OnlyOneSucceeds()
    {
        using var context = new IntegrationTestContext();

        var booking = await CreateBookingAsync(context);

        var approveTask = Task.Run(() => TryAsync(() =>
            context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId))));

        var setStatus = Task.Run(() => TryAsync(() =>
            context.Classrooms.SetClassroomStatusAsync(RoomId, ClassroomStatuses.Maintenance)));

        await Task.WhenAll(approveTask, setStatus);

        var firstResult = await approveTask;
        var setStatusResult = await setStatus;

        Assert.True(firstResult ^ setStatusResult);

        var storedBooking = await context.Bookings.GetBookingAsync(booking.Id);
        var classroom = await context.Classrooms.GetClassroomAsync(RoomId);
        var slots = await context.Schedule.GetClassroomSlotsAsync(RoomId);

        if (firstResult)
        {
            Assert.Equal(BookingStatuses.Approved, storedBooking.Status);
            Assert.Equal(ClassroomStatuses.Available, classroom!.Status);
            Assert.Single(slots);
        }
        else
        {
            Assert.Equal(BookingStatuses.Pending, storedBooking.Status);
            Assert.Equal(ClassroomStatuses.Maintenance, classroom!.Status);
            Assert.Empty(slots);
        }
    }

    private static async Task<bool> TryAsync(Func<Task> operation)
    {
        try
        {
            await operation();
            return true;
        }
        catch (ContractOperationException)
        {
            return false;
        }
    }

    private static Task<BookingDto> CreateBookingAsync(IntegrationTestContext context)
    {
        var start = DateTime.UtcNow.AddHours(1);

        return context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Занятие"));
    }
}
