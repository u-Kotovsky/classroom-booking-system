using ClassroomBooking.Contracts;
using ClassroomBooking.Users.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClassroomBooking.Users;

public sealed class UserService : IUserService, IAuthService
{
    private readonly IDbContextFactory<UsersDbContext> _contextFactory;
    private readonly ILogger<UserService> _logger;
    private readonly IPasswordHasher<UserEntity> _passwordHasher;

    public UserService(
        IDbContextFactory<UsersDbContext> contextFactory,
        ILogger<UserService> logger,
        IPasswordHasher<UserEntity> passwordHasher)
    {
        _contextFactory = contextFactory;
        _logger = logger;
        _passwordHasher = passwordHasher;
    }

    public async Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var items = await context.Users
            .AsNoTracking()
            .OrderBy(user => user.FullName)
            .ToListAsync(cancellationToken);

        return items.Select(user => user.ToDto()).ToList();
    }

    public async Task<UserDto?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var item = await context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);

        return item?.ToDto();
    }

    public async Task<UserDto> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length > 128 ||
            string.IsNullOrWhiteSpace(request.Email) || request.Email.Trim().Length > 128 ||
            !request.Email.Contains('@'))
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        if (!UserRoles.IsValid(request.Role))
        {
            throw new ContractOperationException(ErrorCodes.InvalidUserRole);
        }

        if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 8)
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        var email = request.Email.Trim();
        var normalized = email.ToLowerInvariant();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var exists = await context.Users
            .AnyAsync(user => user.Email.ToLower() == normalized, cancellationToken);

        if (exists)
        {
            LogRejection(ErrorCodes.InvalidRequest);
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        var entity = new UserEntity
        {
            Id = Guid.NewGuid(),
            FullName = request.FullName.Trim(),
            Email = email,
            Role = request.Role
        };

        entity.PasswordHash = _passwordHasher.HashPassword(entity, request.Password);

        context.Users.Add(entity);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            LogRejection(ErrorCodes.InvalidRequest);
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        _logger.LogInformation(
            "User created: {Operation} {Result} UserId={UserId} Role={Role}",
            "CreateUser", "Success", entity.Id, entity.Role);

        return entity.ToDto();
    }

    public async Task<UserDto?> AuthenticateAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            return null;
        }
        var normalized = email.Trim().ToLowerInvariant();
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var user = await context.Users
            .FirstOrDefaultAsync(item => item.Email.ToLower() == normalized, cancellationToken);
        if (user is null || string.IsNullOrEmpty(user.PasswordHash))
        {
            _logger.LogWarning(
                "Authentication rejected: {Operation} {Result} ErrorCode={ErrorCode}",
                "Authenticate", "Rejected", ErrorCodes.Forbidden);
            return null;
        }
        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            _logger.LogWarning(
                "Authentication rejected: {Operation} {Result} ErrorCode={ErrorCode}",
                "Authenticate", "Rejected", ErrorCodes.Forbidden);
            return null;
        }
        _logger.LogInformation(
            "Authentication success: {Operation} {Result} UserId={UserId} Role={Role}",
            "Authenticate", "Success", user.Id, user.Role);
        return user.ToDto();
    }

    private void LogRejection(string errorCode)
    {
        _logger.LogWarning(
            "User registration rejected: {Operation} {Result} ErrorCode={ErrorCode}",
            "CreateUser", "Rejected", errorCode);
    }
}
