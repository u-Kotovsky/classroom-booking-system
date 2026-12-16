using ClassroomBooking.Contracts;
using Npgsql;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class DatabaseIntegrityMigrationTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid OtherRoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c40");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    // Объекты целостности, которые создаёт миграция AddIntegrityConstraints модуля заявок.
    // Исключающее ограничение пересечений принадлежит модулю расписания.
    private static readonly string[] BookingsIntegrityObjects =
    [
        "FK_Bookings_Users",
        "FK_Bookings_Classrooms",
        "FK_ScheduleSlots_Classrooms",
        "FK_ScheduleSlots_Bookings",
        "TR_ScheduleSlots_BookingMatch"
    ];

    private static readonly string[] AllIntegrityObjects =
    [
        .. BookingsIntegrityObjects,
        "EX_ScheduleSlots_NoOverlap"
    ];

    private static string G(Guid value) => IntegrationTestContext.DbGuid(value);

    [Fact]
    public async Task FreshDatabase_ContainsAllIntegrityObjects()
    {
        using var context = new IntegrationTestContext();
        var names = await context.GetConstraintNamesAsync();
        Assert.All(AllIntegrityObjects, name => Assert.Contains(name, names));
    }

    [Fact]
    public async Task AddIntegrityConstraints_Rollback_RemovesObjectsAndCanBeReapplied()
    {
        using var context = new IntegrationTestContext();
        var before = await context.GetConstraintNamesAsync();

        await context.MigrateBookingsAsync("InitialPostgres");
        var after = await context.GetConstraintNamesAsync();
        Assert.All(BookingsIntegrityObjects, name => Assert.DoesNotContain(name, after));
        Assert.Contains("EX_ScheduleSlots_NoOverlap", after);

        await context.MigrateBookingsAsync(null);
        var reapplied = await context.GetConstraintNamesAsync();
        Assert.Equal(before.OrderBy(name => name), reapplied.OrderBy(name => name));
    }

    [Fact]
    public async Task SlotUpdate_ToMissingClassroom_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(2);
        await context.Schedule.BlockSlotAsync(new BlockSlotRequest(OtherRoomId, start, start.AddHours(1)));

        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"UPDATE \"ScheduleSlots\" SET \"ClassroomId\" = {G(Guid.NewGuid())} " +
            $"WHERE \"ClassroomId\" = {G(OtherRoomId)} AND \"BookingId\" IS NULL"));

        var pg = Assert.IsType<PostgresException>(error);
        Assert.Equal("FK_ScheduleSlots_Classrooms", pg.ConstraintName);
    }

    [Fact]
    public async Task SlotUpdate_ToMissingBooking_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);

        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"UPDATE \"ScheduleSlots\" SET \"BookingId\" = {G(Guid.NewGuid())} " +
            $"WHERE \"BookingId\" = {G(booking.Id)}"));

        var pg = Assert.IsType<PostgresException>(error);
        Assert.Equal("FK_ScheduleSlots_Bookings", pg.ConstraintName);
    }

    [Fact]
    public async Task SlotInsert_WithForeignClassroom_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);

        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            "INSERT INTO \"ScheduleSlots\" (\"Id\", \"BookingId\", \"ClassroomId\", \"StartTime\", \"EndTime\", \"Status\") VALUES (" +
            $"{G(Guid.NewGuid())}, {G(booking.Id)}, {G(OtherRoomId)}, " +
            $"{IntegrationTestContext.DbTime(booking.StartTime)}, " +
            $"{IntegrationTestContext.DbTime(booking.EndTime)}, 'Booked')"));

        var pg = Assert.IsType<PostgresException>(error);
        Assert.Contains("SLOT_BOOKING_MISMATCH", pg.Message);
    }

    [Fact]
    public async Task SlotInsert_WithForeignInterval_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);

        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            "INSERT INTO \"ScheduleSlots\" (\"Id\", \"BookingId\", \"ClassroomId\", \"StartTime\", \"EndTime\", \"Status\") VALUES (" +
            $"{G(Guid.NewGuid())}, {G(booking.Id)}, {G(RoomId)}, " +
            $"{IntegrationTestContext.DbTime(booking.StartTime.AddHours(2))}, " +
            $"{IntegrationTestContext.DbTime(booking.EndTime.AddHours(2))}, 'Booked')"));

        var pg = Assert.IsType<PostgresException>(error);
        Assert.Contains("SLOT_BOOKING_MISMATCH", pg.Message);
    }

    [Fact]
    public async Task SlotUpdate_WithIntervalDrift_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);

        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"UPDATE \"ScheduleSlots\" SET \"StartTime\" = {IntegrationTestContext.DbTime(booking.StartTime.AddHours(2))} " +
            $"WHERE \"BookingId\" = {G(booking.Id)}"));

        var pg = Assert.IsType<PostgresException>(error);
        Assert.Contains("SLOT_BOOKING_MISMATCH", pg.Message);
    }

    [Fact]
    public async Task BlockedSlots_WithoutBooking_AreAllowedAndNotUniquePerRoom()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(2);
        await context.Schedule.BlockSlotAsync(new BlockSlotRequest(RoomId, start, start.AddHours(1)));
        await context.Schedule.BlockSlotAsync(
            new BlockSlotRequest(RoomId, start.AddHours(2), start.AddHours(3)));

        var slots = await context.Schedule.GetClassroomSlotsAsync(RoomId);
        Assert.Equal(2, slots.Count);
        Assert.All(slots, slot => Assert.Equal(SlotStatuses.Blocked, slot.Status));
    }

    [Fact]
    public async Task BookingUpdate_ToMissingClassroom_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);

        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"UPDATE \"Bookings\" SET \"ClassroomId\" = {G(Guid.NewGuid())} WHERE \"Id\" = {G(booking.Id)}"));

        var pg = Assert.IsType<PostgresException>(error);
        Assert.Equal("FK_Bookings_Classrooms", pg.ConstraintName);
    }

    [Fact]
    public async Task DeleteGuards_RejectRoomWithOnlyBlocks_AndBookingWithSlot()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(2);
        await context.Schedule.BlockSlotAsync(new BlockSlotRequest(OtherRoomId, start, start.AddHours(1)));

        var roomError = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"DELETE FROM \"Classrooms\" WHERE \"Id\" = {G(OtherRoomId)}"));
        var roomPg = Assert.IsType<PostgresException>(roomError);
        Assert.Equal("FK_ScheduleSlots_Classrooms", roomPg.ConstraintName);

        var booking = await CreateApprovedBookingAsync(context);
        var bookingError = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"DELETE FROM \"Bookings\" WHERE \"Id\" = {G(booking.Id)}"));
        var bookingPg = Assert.IsType<PostgresException>(bookingError);
        Assert.Equal("FK_ScheduleSlots_Bookings", bookingPg.ConstraintName);
    }

    private static async Task<BookingDto> CreateApprovedBookingAsync(IntegrationTestContext context)
    {
        var start = DateTime.UtcNow.AddHours(2);
        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Занятие"));
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));
        return booking;
    }
}
