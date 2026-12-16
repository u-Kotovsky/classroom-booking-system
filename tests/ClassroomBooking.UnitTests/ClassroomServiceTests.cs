using ClassroomBooking.Classrooms;
using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace ClassroomBooking.UnitTests;

public class ClassroomServiceTests
{
    private static readonly Guid AvailableRoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c41");
    private static readonly Guid MaintenanceRoomId = Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42");

    [Fact]
    public async Task GetClassroomsAsync_WithMinCapacityFilter_ReturnsOnlyLargeRooms()
    {
        await using var database = await TestDatabase.CreateAsync();

        var rooms = await database.Service.GetClassroomsAsync(new ClassroomFilter(MinCapacity: 25));

        Assert.Equal(2, rooms.Count);
        Assert.All(rooms, room => Assert.True(room.Capacity >= 25));
    }

    [Fact]
    public async Task GetClassroomAsync_WithMaintenanceRoom_ReturnsMaintenanceStatus()
    {
        await using var database = await TestDatabase.CreateAsync();

        var room = await database.Service.GetClassroomAsync(MaintenanceRoomId);

        Assert.NotNull(room);
        Assert.Equal(ClassroomStatuses.Maintenance, room.Status);
    }

    [Fact]
    public async Task SetClassroomStatusAsync_WithValidStatus_UpdatesRoom()
    {
        await using var database = await TestDatabase.CreateAsync();

        var updated = await database.Service.SetClassroomStatusAsync(AvailableRoomId, ClassroomStatuses.Unavailable);
        var stored = await database.Service.GetClassroomAsync(AvailableRoomId);

        Assert.Equal(ClassroomStatuses.Unavailable, updated.Status);
        Assert.NotNull(stored);
        Assert.Equal(ClassroomStatuses.Unavailable, stored.Status);
    }

    [Fact]
    public async Task SetClassroomStatusAsync_WithUnknownStatus_ThrowsInvalidClassroomStatus()
    {
        await using var database = await TestDatabase.CreateAsync();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            database.Service.SetClassroomStatusAsync(AvailableRoomId, "Broken"));

        Assert.Equal(ErrorCodes.InvalidClassroomStatus, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateClassroomAsync_WithZeroCapacity_ThrowsInvalidRequest()
    {
        await using var database = await TestDatabase.CreateAsync();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            database.Service.CreateClassroomAsync(new CreateClassroomRequest("А-1", "Корпус А", 0, "Лекционная")));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateClassroomAsync_WithTooLongName_ThrowsInvalidRequest()
    {
        await using var database = await TestDatabase.CreateAsync();
        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            database.Service.CreateClassroomAsync(
                new CreateClassroomRequest(new string('А', 65), "Корпус А", 10, "Лекционная")));
        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task UpdateClassroomAsync_WithValidData_UpdatesRoom()
    {
        await using var database = await TestDatabase.CreateAsync();
        var updated = await database.Service.UpdateClassroomAsync(
            AvailableRoomId, new UpdateClassroomRequest("Б-311", "Корпус Б", 24, "Лабораторная"));
        var stored = await database.Service.GetClassroomAsync(AvailableRoomId);
        Assert.Equal("Б-311", updated.Name);
        Assert.NotNull(stored);
        Assert.Equal(24, stored!.Capacity);
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly string _databaseName;

        private TestDatabase(string databaseName, ClassroomService service)
        {
            _databaseName = databaseName;
            Service = service;
        }

        public ClassroomService Service { get; }

        public static async Task<TestDatabase> CreateAsync()
        {
            var databaseName = $"cb_unit_classrooms_{Guid.NewGuid():N}";
            PostgresTestServer.CreateDatabase(databaseName);
            var options = new DbContextOptionsBuilder<ClassroomsDbContext>()
                .UseNpgsql($"{PostgresTestServer.BaseConnectionString};Database={databaseName}")
                .Options;
            await using (var context = new ClassroomsDbContext(options))
            {
                await context.Database.MigrateAsync();
            }
            var factory = new SharedConnectionFactory(options);
            var service = new ClassroomService(
                factory,
                new EmptyScheduleQuery(),
                NullLogger<ClassroomService>.Instance);
            return new TestDatabase(databaseName, service);
        }

        public ValueTask DisposeAsync()
        {
            PostgresTestServer.DropDatabase(_databaseName);
            return ValueTask.CompletedTask;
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

    private sealed class EmptyScheduleQuery : IScheduleQueryService
    {
        public Task<IReadOnlyList<ScheduleSlotDto>> GetClassroomSlotsAsync(
            Guid classroomId,
            DateTime? rangeStart = null,
            DateTime? rangeEnd = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<ScheduleSlotDto>>([]);
        }

        public Task<IReadOnlyCollection<Guid>> GetBusyClassroomIdsAsync(
            DateTime startTime,
            DateTime endTime,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyCollection<Guid>>([]);
        }

        public Task<bool> HasActiveSlotsAsync(Guid classroomId, DateTime moment, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
    }
}
