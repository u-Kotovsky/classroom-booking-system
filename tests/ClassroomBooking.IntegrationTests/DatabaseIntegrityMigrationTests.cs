using ClassroomBooking.Bookings.Data;
using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Contracts;
using ClassroomBooking.Schedule.Data;
using ClassroomBooking.Users.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace ClassroomBooking.IntegrationTests;

public class DatabaseIntegrityMigrationTests
{
    private static readonly Guid RoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f");
    private static readonly Guid OtherRoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c40");
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static readonly string[] ReferentialTriggers =
    [
        "trg_Bookings_User_Insert",
        "trg_Bookings_Classroom_Insert",
        "trg_Bookings_Refs_Update",
        "trg_Bookings_Delete_Guard",
        "trg_ScheduleSlots_Classroom_Insert",
        "trg_ScheduleSlots_Classroom_Update",
        "trg_ScheduleSlots_Booking_Insert",
        "trg_ScheduleSlots_Booking_Update",
        "trg_ScheduleSlots_BookingMatch_Insert",
        "trg_ScheduleSlots_BookingMatch_Update",
        "trg_Users_Delete_Guard",
        "trg_Classrooms_Delete_Guard"
    ];

    private static string G(Guid value) => IntegrationTestContext.DbGuid(value);

    [Fact]
    public async Task FreshDatabase_ContainsAllIntegrityTriggers()
    {
        using var context = new IntegrationTestContext();
        var names = await context.GetTriggerNamesAsync();
        Assert.All(ReferentialTriggers, name => Assert.Contains(name, names));
        Assert.Contains("trg_ScheduleSlots_NoOverlap_Insert", names);
        Assert.Contains("trg_ScheduleSlots_NoOverlap_Update", names);
    }

    [Fact]
    public async Task AddReferentialIntegrity_Rollback_RemovesTriggersAndCanBeReapplied()
    {
        using var context = new IntegrationTestContext();
        var before = await context.GetTriggerNamesAsync();

        await context.MigrateBookingsAsync("20261210071524_AddBookingVersion");
        var after = await context.GetTriggerNamesAsync();
        Assert.All(ReferentialTriggers, name => Assert.DoesNotContain(name, after));
        Assert.Contains("trg_ScheduleSlots_NoOverlap_Insert", after);

        await context.MigrateBookingsAsync(null);
        var reapplied = await context.GetTriggerNamesAsync();
        Assert.Equal(before.OrderBy(n => n), reapplied.OrderBy(n => n));
    }

    [Fact]
    public async Task ScheduleRebuild_RollbackAndReapply_RestoresIntegrityTriggers()
    {
        using var context = new IntegrationTestContext();
        var before = await context.GetTriggerNamesAsync();

        // Пересоздание ScheduleSlots возможно только без ссылающихся на неё триггеров.
        await context.MigrateBookingsAsync("20261210071524_AddBookingVersion");
        await context.MigrateScheduleAsync("20261210071908_AddScheduleOverlapGuard");
        await context.MigrateScheduleAsync(null);

        // Пересоздание таблицы удаляет её триггеры, в том числе запрет пересечений.
        var rebuilt = await context.GetTriggerNamesAsync();
        Assert.DoesNotContain("trg_ScheduleSlots_BookingMatch_Insert", rebuilt);

        // Восстановление: повторное применение миграций триггеров модуля Bookings.
        await context.MigrateBookingsAsync(null);
        var restored = await context.GetTriggerNamesAsync();
        Assert.Contains("trg_ScheduleSlots_NoOverlap_Insert", restored);
        Assert.Equal(before.OrderBy(n => n), restored.OrderBy(n => n));
    }

    [Fact]
    public async Task SlotUpdate_ToMissingClassroom_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);
        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"UPDATE ScheduleSlots SET ClassroomId = {G(Guid.NewGuid())} WHERE BookingId = {G(booking.Id)}"));
        Assert.IsType<SqliteException>(error);
        Assert.Contains("FK_SLOT_CLASSROOM", error!.Message);
    }

    [Fact]
    public async Task SlotUpdate_ToMissingBooking_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);
        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"UPDATE ScheduleSlots SET BookingId = {G(Guid.NewGuid())} WHERE BookingId = {G(booking.Id)}"));
        Assert.IsType<SqliteException>(error);
        Assert.Contains("FK_SLOT_BOOKING", error!.Message);
    }

    [Fact]
    public async Task SlotInsert_WithForeignClassroom_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);
        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            "INSERT INTO ScheduleSlots (Id, BookingId, ClassroomId, StartTime, EndTime, Status) VALUES (" +
            $"{G(Guid.NewGuid())}, {G(booking.Id)}, {G(OtherRoomId)}, " +
            $"{IntegrationTestContext.DbTime(booking.StartTime)}, " +
            $"{IntegrationTestContext.DbTime(booking.EndTime)}, 'Booked')"));
        Assert.IsType<SqliteException>(error);
        Assert.Contains("SLOT_BOOKING_MISMATCH", error!.Message);
    }

    [Fact]
    public async Task SlotInsert_WithForeignInterval_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);
        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            "INSERT INTO ScheduleSlots (Id, BookingId, ClassroomId, StartTime, EndTime, Status) VALUES (" +
            $"{G(Guid.NewGuid())}, {G(booking.Id)}, {G(RoomId)}, " +
            $"{IntegrationTestContext.DbTime(booking.StartTime.AddHours(2))}, " +
            $"{IntegrationTestContext.DbTime(booking.EndTime.AddHours(2))}, 'Booked')"));
        Assert.IsType<SqliteException>(error);
        Assert.Contains("SLOT_BOOKING_MISMATCH", error!.Message);
    }

    [Fact]
    public async Task SlotUpdate_WithIntervalDrift_IsRejected()
    {
        using var context = new IntegrationTestContext();
        var booking = await CreateApprovedBookingAsync(context);
        var error = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"UPDATE ScheduleSlots SET StartTime = {IntegrationTestContext.DbTime(booking.StartTime.AddHours(2))} " +
            $"WHERE BookingId = {G(booking.Id)}"));
        Assert.IsType<SqliteException>(error);
        Assert.Contains("SLOT_BOOKING_MISMATCH", error!.Message);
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
            $"UPDATE Bookings SET ClassroomId = {G(Guid.NewGuid())} WHERE Id = {G(booking.Id)}"));
        Assert.IsType<SqliteException>(error);
        Assert.Contains("FK_BOOKING_REFS", error!.Message);
    }

    [Fact]
    public async Task DeleteGuards_RejectRoomWithOnlyBlocks_AndBookingWithSlot()
    {
        using var context = new IntegrationTestContext();
        var start = DateTime.UtcNow.AddHours(2);
        await context.Schedule.BlockSlotAsync(new BlockSlotRequest(OtherRoomId, start, start.AddHours(1)));
        var roomError = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"DELETE FROM Classrooms WHERE Id = {G(OtherRoomId)}"));
        Assert.IsType<SqliteException>(roomError);
        Assert.Contains("FK_CLASSROOM_IN_USE", roomError!.Message);

        var booking = await CreateApprovedBookingAsync(context);
        var bookingError = await Record.ExceptionAsync(() => context.ExecuteSqlAsync(
            $"DELETE FROM Bookings WHERE Id = {G(booking.Id)}"));
        Assert.IsType<SqliteException>(bookingError);
        Assert.Contains("FK_BOOKING_IN_USE", bookingError!.Message);
    }

    [Fact]
    public async Task LegacyDatabase_Upgrade_PreservesDataAndConvertsReservedStatus()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cb-legacy-{Guid.NewGuid():N}.db");
        try
        {
            var classrooms = Factory<ClassroomsDbContext>(path, "__EFMigrationsHistory_Classrooms", o => new ClassroomsDbContext(o));
            var users = Factory<UsersDbContext>(path, "__EFMigrationsHistory_Users", o => new UsersDbContext(o));
            var schedule = Factory<ScheduleDbContext>(path, "__EFMigrationsHistory_Schedule", o => new ScheduleDbContext(o));
            var bookings = Factory<BookingsDbContext>(path, "__EFMigrationsHistory_Bookings", o => new BookingsDbContext(o));

            Migrate(classrooms, "20261210082303_AddClassroomEquipment");
            Migrate(users, null);
            Migrate(schedule, "20261210071908_AddScheduleOverlapGuard");
            Migrate(bookings, "20261210071524_AddBookingVersion");

            var bookingId = Guid.NewGuid();
            var start = DateTime.UtcNow.AddHours(2);
            var end = start.AddHours(1);
            await ExecuteSqlAsync(bookings, $"UPDATE Classrooms SET Status = 'Reserved' WHERE Id = {G(RoomId)}");
            await ExecuteSqlAsync(bookings,
                "INSERT INTO Bookings (Id, UserId, ClassroomId, StartTime, EndTime, Purpose, Status, Version) VALUES (" +
                $"{G(bookingId)}, {G(StudentId)}, {G(RoomId)}, {IntegrationTestContext.DbTime(start)}, " +
                $"{IntegrationTestContext.DbTime(end)}, 'Старая заявка', 'Approved', 0)");
            await ExecuteSqlAsync(bookings,
                "INSERT INTO ScheduleSlots (Id, BookingId, ClassroomId, StartTime, EndTime, Status) VALUES (" +
                $"{G(Guid.NewGuid())}, {G(bookingId)}, {G(RoomId)}, {IntegrationTestContext.DbTime(start)}, " +
                $"{IntegrationTestContext.DbTime(end)}, 'Booked')");

            Migrate(classrooms, null);
            Migrate(users, null);
            Migrate(schedule, null);
            Migrate(bookings, null);

            await using var classroomsContext = classrooms.CreateDbContext();
            var room = await classroomsContext.Classrooms.AsNoTracking().FirstAsync(c => c.Id == RoomId);
            Assert.Equal(ClassroomStatuses.Available, room.Status);
            Assert.Equal("А-101", room.NameKey);
            Assert.Equal("КОРПУС А", room.BuildingKey);
            Assert.Equal(4, await classroomsContext.Classrooms.CountAsync());

            await using var usersContext = users.CreateDbContext();
            Assert.Equal(3, await usersContext.Users.CountAsync());

            await using var bookingsContext = bookings.CreateDbContext();
            var stored = await bookingsContext.Bookings.AsNoTracking().FirstAsync(b => b.Id == bookingId);
            Assert.Equal("Старая заявка", stored.Purpose);

            await using var scheduleContext = schedule.CreateDbContext();
            var slot = await scheduleContext.Slots.AsNoTracking().FirstAsync(s => s.BookingId == bookingId);
            Assert.Equal(RoomId, slot.ClassroomId);

            var triggers = await QueryStringsAsync(bookings,
                "SELECT name FROM sqlite_master WHERE type = 'trigger' AND name LIKE 'trg_%'");
            Assert.All(ReferentialTriggers, name => Assert.Contains(name, triggers));
            var indexes = await QueryStringsAsync(bookings,
                "SELECT name FROM sqlite_master WHERE type = 'index' AND name = 'IX_Classrooms_BuildingKey_NameKey'");
            Assert.Single(indexes);

            var duplicate = await Record.ExceptionAsync(() => ExecuteSqlAsync(classrooms,
                "INSERT INTO Classrooms (Id, Name, NameKey, Building, BuildingKey, Capacity, Type, Status, Equipment) " +
                $"VALUES ({G(Guid.NewGuid())}, 'А-101', 'А-101', 'Корпус А', 'КОРПУС А', 5, 'Лекционная', 'Available', '')"));
            Assert.IsType<SqliteException>(duplicate);
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task LegacyDatabase_WithDuplicateNames_FailsWithClearDiagnostic()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cb-legacy-dup-{Guid.NewGuid():N}.db");
        try
        {
            var classrooms = Factory<ClassroomsDbContext>(path, "__EFMigrationsHistory_Classrooms", o => new ClassroomsDbContext(o));
            Migrate(classrooms, "20261210082303_AddClassroomEquipment");
            await ExecuteSqlAsync(classrooms,
                "INSERT INTO Classrooms (Id, Name, Building, Capacity, Type, Status, Equipment) VALUES (" +
                $"{G(Guid.NewGuid())}, 'A-900', 'Корпус В', 10, 'Лекционная', 'Available', '')");
            await ExecuteSqlAsync(classrooms,
                "INSERT INTO Classrooms (Id, Name, Building, Capacity, Type, Status, Equipment) VALUES (" +
                $"{G(Guid.NewGuid())}, 'a-900', 'Корпус В', 12, 'Лекционная', 'Available', '')");

            var error = Record.Exception(() => Migrate(classrooms, null));
            Assert.NotNull(error);
            Assert.Contains("CLASSROOM_DUPLICATE_CONFLICT", error!.ToString());
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    private static async Task<BookingDto> CreateApprovedBookingAsync(IntegrationTestContext context)
    {
        var start = DateTime.UtcNow.AddHours(2);
        var booking = await context.Bookings.CreateBookingAsync(
            new CreateBookingRequest(StudentId, RoomId, start, start.AddHours(1), "Занятие"));
        await context.Bookings.ApproveBookingAsync(new ApproveBookingRequest(booking.Id, AdminId));
        return booking;
    }

    private static IDbContextFactory<TContext> Factory<TContext>(
        string path, string historyTable, Func<DbContextOptions<TContext>, TContext> creator)
        where TContext : DbContext =>
        new SimpleFactory<TContext>(
            new DbContextOptionsBuilder<TContext>()
                .UseSqlite($"Data Source={path};Pooling=False", sqlite => sqlite.MigrationsHistoryTable(historyTable))
                .Options,
            creator);

    private static void Migrate<TContext>(IDbContextFactory<TContext> factory, string? target)
        where TContext : DbContext
    {
        using var context = factory.CreateDbContext();
        context.GetService<IMigrator>().Migrate(target);
    }

    private static async Task ExecuteSqlAsync<TContext>(IDbContextFactory<TContext> factory, string sql)
        where TContext : DbContext
    {
        await using var context = factory.CreateDbContext();
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task<List<string>> QueryStringsAsync<TContext>(IDbContextFactory<TContext> factory, string sql)
        where TContext : DbContext
    {
        await using var context = factory.CreateDbContext();
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var result = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(reader.GetString(0));
        }
        return result;
    }

    private static void DeleteDatabase(string path)
    {
        foreach (var suffix in new[] { string.Empty, "-journal", "-wal", "-shm" })
        {
            if (File.Exists(path + suffix))
            {
                File.Delete(path + suffix);
            }
        }
    }

    private sealed class SimpleFactory<TContext> : IDbContextFactory<TContext>
        where TContext : DbContext
    {
        private readonly DbContextOptions<TContext> _options;
        private readonly Func<DbContextOptions<TContext>, TContext> _creator;

        public SimpleFactory(DbContextOptions<TContext> options, Func<DbContextOptions<TContext>, TContext> creator)
        {
            _options = options;
            _creator = creator;
        }

        public TContext CreateDbContext() => _creator(_options);
    }
}
