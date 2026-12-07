using ClassroomBooking.Contracts;
using ClassroomBooking.Users;
using ClassroomBooking.Users.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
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
            service.CreateUserAsync(new CreateUserRequest("Сидоров С.С.", "sidorov@edu.local", "Guest", "Pass123!")));

        Assert.Equal(ErrorCodes.InvalidUserRole, exception.ErrorCode);
    }

    [Fact]
    public async Task CreateUserAsync_WithExistingEmail_ThrowsInvalidRequest()
    {
        using var database = SqliteTestDatabase<UsersDbContext>.Create(options => new UsersDbContext(options));
        var service = new UserService(database.Factory, NullLogger<UserService>.Instance, new PasswordHasher<UserEntity>());

        var exception = await Assert.ThrowsAsync<ContractOperationException>(() =>
            service.CreateUserAsync(new CreateUserRequest("Дубль П.П.", "petrov@edu.local", UserRoles.Student, "Pass123!")));

        Assert.Equal(ErrorCodes.InvalidRequest, exception.ErrorCode);
    }

    [Fact]
    public async Task AuthenticateAsync_WithValidPassword_ReturnsUser()
    {
        using var database = SqliteTestDatabase<UsersDbContext>.Create(options => new UsersDbContext(options));
        await SetPasswordAsync(database, "petrov@edu.local", "Test123!");
        var service = new UserService(database.Factory, NullLogger<UserService>.Instance, new PasswordHasher<UserEntity>());
        var user = await service.AuthenticateAsync("petrov@edu.local", "Test123!");
        Assert.NotNull(user);
        Assert.Equal(UserRoles.Student, user!.Role);
    }

    [Fact]
    public async Task AuthenticateAsync_WithWrongPassword_ReturnsNull()
    {
        using var database = SqliteTestDatabase<UsersDbContext>.Create(options => new UsersDbContext(options));
        await SetPasswordAsync(database, "petrov@edu.local", "Test123!");
        var service = new UserService(database.Factory, NullLogger<UserService>.Instance, new PasswordHasher<UserEntity>());
        var user = await service.AuthenticateAsync("petrov@edu.local", "Wrong123!");
        Assert.Null(user);
    }

    [Fact]
    public async Task AuthenticateAsync_WithUnknownEmail_ReturnsNull()
    {
        using var database = SqliteTestDatabase<UsersDbContext>.Create(options => new UsersDbContext(options));
        var service = new UserService(database.Factory, NullLogger<UserService>.Instance, new PasswordHasher<UserEntity>());
        var user = await service.AuthenticateAsync("unknown@edu.local", "Test123!");
        Assert.Null(user);
    }

    [Fact]
    public async Task CreateUserAsync_WithPassword_AllowsAuthentication()
    {
        using var database = SqliteTestDatabase<UsersDbContext>.Create(options => new UsersDbContext(options));
        var service = new UserService(database.Factory, NullLogger<UserService>.Instance, new PasswordHasher<UserEntity>());
        await service.CreateUserAsync(new CreateUserRequest("Сидоров С.С.", "sidorov@edu.local", UserRoles.Student, "Pass123!"));
        Assert.NotNull(await service.AuthenticateAsync("sidorov@edu.local", "Pass123!"));
    }

    private static async Task SetPasswordAsync(SqliteTestDatabase<UsersDbContext> database, string email, string password)
    {
        await using var context = database.Factory.CreateDbContext();
        var user = await context.Users.FirstAsync(item => item.Email == email);
        user.PasswordHash = new PasswordHasher<UserEntity>().HashPassword(user, password);
        await context.SaveChangesAsync();
    }
}
