using System.Collections.Concurrent;
using ClassroomBooking.Contracts;
using Microsoft.Extensions.Logging;

namespace ClassroomBooking.Users;

public sealed class UserService : IUserService
{
    private readonly ConcurrentDictionary<Guid, UserDto> _users = new();
    private readonly ILogger<UserService> _logger;

    public UserService(ILogger<UserService> logger)
    {
        _logger = logger;
        Seed(
            new UserDto(Guid.Parse("11111111-1111-4111-8111-111111111111"), "Администратор системы", "admin@edu.local", UserRoles.Admin),
            new UserDto(Guid.Parse("22222222-2222-4222-8222-222222222222"), "Иванов И.И.", "ivanov@edu.local", UserRoles.Teacher),
            new UserDto(Guid.Parse("33333333-3333-4333-8333-333333333333"), "Петров П.П.", "petrov@edu.local", UserRoles.Student));
    }

    public Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<UserDto> result = _users.Values.OrderBy(u => u.FullName).ToList();
        return Task.FromResult(result);
    }

    public Task<UserDto?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_users.TryGetValue(userId, out var user) ? user : null);
    }

    public Task<UserDto> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(request.FullName) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            !request.Email.Contains('@'))
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        if (!UserRoles.IsValid(request.Role))
        {
            throw new ContractOperationException(ErrorCodes.InvalidUserRole);
        }

        var email = request.Email.Trim();

        if (_users.Values.Any(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)))
        {
            _logger.LogWarning(
                "User registration rejected: {Operation} {Result} ErrorCode={ErrorCode}",
                "CreateUser", "Rejected", ErrorCodes.InvalidRequest);
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        var user = new UserDto(Guid.NewGuid(), request.FullName.Trim(), email, request.Role);
        _users[user.Id] = user;

        _logger.LogInformation(
            "User created: {Operation} {Result} UserId={UserId} Role={Role}",
            "CreateUser", "Success", user.Id, user.Role);

        return Task.FromResult(user);
    }

    private void Seed(params UserDto[] users)
    {
        foreach (var user in users)
        {
            _users[user.Id] = user;
        }
    }
}
