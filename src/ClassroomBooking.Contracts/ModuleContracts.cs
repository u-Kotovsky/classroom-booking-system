namespace ClassroomBooking.Contracts;

public interface IClassroomService
{
    Task<IReadOnlyList<ClassroomDto>> GetClassroomsAsync(
        ClassroomFilter? filter = null,
        CancellationToken cancellationToken = default);

    Task<ClassroomDto?> GetClassroomAsync(
        Guid classroomId,
        CancellationToken cancellationToken = default);

    Task<ClassroomDto> CreateClassroomAsync(
        CreateClassroomRequest request,
        CancellationToken cancellationToken = default);

    Task<ClassroomDto> UpdateClassroomAsync(
        Guid classroomId,
        UpdateClassroomRequest request,
        CancellationToken cancellationToken = default);

    Task<ClassroomDto> SetClassroomStatusAsync(
        Guid classroomId,
        string status,
        CancellationToken cancellationToken = default);
}

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken cancellationToken = default);

    Task<UserDto?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<UserDto> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default);
}

public interface IScheduleQueryService
{
    Task<IReadOnlyList<ScheduleSlotDto>> GetClassroomSlotsAsync(
        Guid classroomId,
        DateTime? rangeStart = null,
        DateTime? rangeEnd = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Guid>> GetBusyClassroomIdsAsync(
        DateTime startTime,
        DateTime endTime,
        CancellationToken cancellationToken = default);

    Task<bool> HasActiveSlotsAsync(
        Guid classroomId,
        DateTime moment,
        CancellationToken cancellationToken = default);
}

public interface IAuthService
{
    Task<UserDto?> AuthenticateAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default);
}

public interface IScheduleBlockService
{
    Task<ScheduleSlotDto> BlockSlotAsync(
        BlockSlotRequest request,
        CancellationToken cancellationToken = default);

    Task UnblockSlotAsync(
        Guid classroomId,
        Guid slotId,
        CancellationToken cancellationToken = default);
}
