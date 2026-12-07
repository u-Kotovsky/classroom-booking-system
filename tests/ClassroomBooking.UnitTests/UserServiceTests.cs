using ClassroomBooking.Contracts;
using ClassroomBooking.Users;
using ClassroomBooking.Users.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace ClassroomBooking.UnitTests;

public class UserServiceTests
{
    private static readonly Guid StudentId = Guid.Parse("33333333-3333-4333-8333-333333333333");

    [Fact]
    public async Task GetUserAsync_WithSeedStudent_ReturnsStudentRole()
    {
        using var database = SqliteTestDatabase<UsersDbContext>.Create(options => new UsersDbContext(options));
        var service = new UserService(database.Factory, NullLogger<UserService>.Instance, new PasswordHasher<UserEntity>());

        var user = await service.GetUserAsync(StudentId);

        Assert.NotNull(user);
        Assert.Equal(UserRoles.Student, user.Role);
    }

    [Fact]
    public async Task CreateUserAsync_WithUnknownRole_ThrowsInvalidUserRole()
    {
        using var database = SqliteTestDatabase<UsersDbContext>.Create(options => new UsersDbContext(options));
        var service = new UserService(database.Factory, NullLogger<UserService>.Instance, new PasswordHasher<UserEntity>());

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            service.CreateUserAsync(new CreateUserRequest("Сидоров С.С.", "sidorov@edu.local", "Guest")));

        Assert.Equal(ErrorCodes.InvalidUserRole, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateUserAsync_WithExistingEmail_ThrowsInvalidRequest()
    {
        using var database = SqliteTestDatabase<UsersDbContext>.Create(options => new UsersDbContext(options));
        var service = new UserService(database.Factory, NullLogger<UserService>.Instance, new PasswordHasher<UserEntity>());

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            service.CreateUserAsync(new CreateUserRequest("Дубль П.П.", "petrov@edu.local", UserRoles.Student)));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }
}
