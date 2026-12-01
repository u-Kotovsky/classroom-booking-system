using ClassroomBooking.Classrooms;
using ClassroomBooking.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClassroomBooking.UnitTests;

public class ClassroomServiceTests
{
    private static ClassroomService CreateService() =>
        new(NullLogger<ClassroomService>.Instance);

    [Fact]
    public async Task GetClassroomsAsync_ReturnsSeededCatalog()
    {
        var service = CreateService();

        var classrooms = await service.GetClassroomsAsync();

        Assert.Equal(4, classrooms.Count);
    }

    [Fact]
    public async Task GetClassroomsAsync_WhenMinCapacityFilter_ReturnsLargeRooms()
    {
        var service = CreateService();

        var classrooms = await service.GetClassroomsAsync(new ClassroomFilter(MinCapacity: 25));

        Assert.Equal(2, classrooms.Count);
        Assert.All(classrooms, classroom => Assert.True(classroom.Capacity >= 25));
    }

    [Fact]
    public async Task GetClassroomAsync_WhenClassroomMissing_ReturnsNull()
    {
        var service = CreateService();

        var classroom = await service.GetClassroomAsync(Guid.NewGuid());

        Assert.Null(classroom);
    }

    [Fact]
    public async Task CreateClassroomAsync_WhenCapacityIsZero_ThrowsInvalidRequest()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            service.CreateClassroomAsync(new CreateClassroomRequest("A-102", "Building A", 0, "Seminar")));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task SetClassroomStatusAsync_WhenStatusUnknown_ThrowsInvalidClassroomStatus()
    {
        var service = CreateService();
        var classroom = (await service.GetClassroomsAsync())[0];

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            service.SetClassroomStatusAsync(classroom.Id, "Broken"));

        Assert.Equal(ErrorCodes.InvalidClassroomStatus, exception.ErrorCode);
    }

    [Fact]
    public async Task SetClassroomStatusAsync_WhenClassroomMissing_ThrowsClassroomNotFound()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            service.SetClassroomStatusAsync(Guid.NewGuid(), ClassroomStatuses.Maintenance));

        Assert.Equal(ErrorCodes.ClassroomNotFound, exception.ErrorCode);
    }
}
