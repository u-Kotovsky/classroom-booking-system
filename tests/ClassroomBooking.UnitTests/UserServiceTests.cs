using ClassroomBooking.Contracts;
using ClassroomBooking.Users;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClassroomBooking.UnitTests;

public class UserServiceTests
{
    private static UserService CreateService() =>
        new(NullLogger<UserService>.Instance);

    [Fact]
    public async Task GetUserAsync_ReturnsSeededAdministrator()
    {
        var service = CreateService();

        var user = await service.GetUserAsync(Guid.Parse("11111111-1111-4111-8111-111111111111"));

        Assert.NotNull(user);
        Assert.Equal(UserRoles.Admin, user.Role);
    }

    [Fact]
    public async Task GetUserAsync_WhenUserMissing_ReturnsNull()
    {
        var service = CreateService();

        var user = await service.GetUserAsync(Guid.NewGuid());

        Assert.Null(user);
    }

    [Fact]
    public async Task CreateUserAsync_WhenRoleUnknown_ThrowsInvalidUserRole()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            service.CreateUserAsync(new CreateUserRequest("Ivanov I.I.", "ivanov.new@edu.local", "Manager")));

        Assert.Equal(ErrorCodes.InvalidUserRole, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateUserAsync_WhenEmailDuplicated_ThrowsInvalidRequest()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            service.CreateUserAsync(new CreateUserRequest("Sidorov S.S.", "admin@edu.local", UserRoles.Student)));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateUserAsync_WhenEmailInvalid_ThrowsInvalidRequest()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            service.CreateUserAsync(new CreateUserRequest("Sidorov S.S.", "invalid-email", UserRoles.Student)));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }
}
