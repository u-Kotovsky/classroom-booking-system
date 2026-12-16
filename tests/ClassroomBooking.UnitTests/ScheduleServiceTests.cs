using ClassroomBooking.Contracts;
using ClassroomBooking.Schedule;
using ClassroomBooking.Schedule.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClassroomBooking.UnitTests;

public class ScheduleServiceTests
{
    [Fact]
    public async Task CheckAvailabilityAsync_WhenNoOverlap_ReturnsAvailable()
    {
        using var database = PostgresTestDatabase<ScheduleDbContext>.Create(options => new ScheduleDbContext(options));
        var service = new ScheduleService(database.Factory, NullLogger<ScheduleService>.Instance);

        var classroomId = Guid.NewGuid();
        var startTime = DateTime.UtcNow;
        var endTime = startTime.AddHours(1);

        var result = await service.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(classroomId, startTime, endTime));

        Assert.True(result.IsAvailable);
        Assert.Null(result.ErrorCode);
    }

    [Fact]
    public async Task CheckAvailabilityAsync_WhenEndTimeBeforeStartTime_ReturnsInvalidTimeInterval()
    {
        using var database = PostgresTestDatabase<ScheduleDbContext>.Create(options => new ScheduleDbContext(options));
        var service = new ScheduleService(database.Factory, NullLogger<ScheduleService>.Instance);

        var classroomId = Guid.NewGuid();
        var startTime = DateTime.UtcNow.AddHours(1);
        var endTime = DateTime.UtcNow;

        var result = await service.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(classroomId, startTime, endTime));

        Assert.False(result.IsAvailable);
        Assert.Equal(ErrorCodes.InvalidTimeInterval, result.ErrorCode);
    }

    [Fact]
    public async Task CheckAvailabilityAsync_WhenSlotReserved_ReturnsScheduleConflict()
    {
        using var database = PostgresTestDatabase<ScheduleDbContext>.Create(options => new ScheduleDbContext(options));
        var service = new ScheduleService(database.Factory, NullLogger<ScheduleService>.Instance);

        var classroomId = Guid.NewGuid();
        var startTime = DateTime.UtcNow;
        var endTime = startTime.AddHours(1);

        await service.ReserveSlotAsync(
            new ReserveSlotRequest(Guid.NewGuid(), classroomId, startTime, endTime));

        var result = await service.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(classroomId, startTime.AddMinutes(30), endTime.AddMinutes(30)));

        Assert.False(result.IsAvailable);
        Assert.Equal(ErrorCodes.ScheduleConflict, result.ErrorCode);
    }

    [Fact]
    public async Task ReserveSlotAsync_WhenAdjacentToExistingBooking_Succeeds()
    {
        using var database = PostgresTestDatabase<ScheduleDbContext>.Create(options => new ScheduleDbContext(options));
        var service = new ScheduleService(database.Factory, NullLogger<ScheduleService>.Instance);
        var classroomId = Guid.NewGuid();
        var firstStart = ContractTime.ToUtc(DateTime.UtcNow);
        var firstEnd = firstStart.AddHours(1);

        await service.ReserveSlotAsync(
            new ReserveSlotRequest(Guid.NewGuid(), classroomId, firstStart, firstEnd));

        // Смежный интервал: начало второго == конец первого
        var secondStart = firstEnd;
        var secondEnd = firstEnd.AddHours(1);
        var secondSlot = await service.ReserveSlotAsync(
            new ReserveSlotRequest(Guid.NewGuid(), classroomId, secondStart, secondEnd));

        Assert.Equal(SlotStatuses.Booked, secondSlot.Status);
        Assert.Equal(secondStart, secondSlot.StartTime);
    }
}
