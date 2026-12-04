using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClassroomBooking.Classrooms;

public sealed class ClassroomService : IClassroomService
{
    private readonly IDbContextFactory<ClassroomsDbContext> _contextFactory;
    private readonly ILogger<ClassroomService> _logger;

    public ClassroomService(
        IDbContextFactory<ClassroomsDbContext> contextFactory,
        ILogger<ClassroomService> logger)
    {
        _contextFactory = contextFactory;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ClassroomDto>> GetClassroomsAsync(
        ClassroomFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.Classrooms.AsNoTracking();

        if (filter is not null)
        {
            if (!string.IsNullOrWhiteSpace(filter.Building))
            {
                query = query.Where(item => item.Building == filter.Building);
            }

            if (!string.IsNullOrWhiteSpace(filter.Type))
            {
                query = query.Where(item => item.Type == filter.Type);
            }

            if (filter.MinCapacity is int minCapacity)
            {
                query = query.Where(item => item.Capacity >= minCapacity);
            }

            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                query = query.Where(item => item.Status == filter.Status);
            }
        }

        var items = await query
            .OrderBy(item => item.Building)
            .ThenBy(item => item.Name)
            .ToListAsync(cancellationToken);

        return items.Select(item => item.ToDto()).ToList();
    }

    public async Task<ClassroomDto?> GetClassroomAsync(
        Guid classroomId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var item = await context.Classrooms
            .AsNoTracking()
            .FirstOrDefaultAsync(classroom => classroom.Id == classroomId, cancellationToken);

        return item?.ToDto();
    }

    public async Task<ClassroomDto> CreateClassroomAsync(
        CreateClassroomRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(request.Name, request.Building, request.Capacity, request.Type);

        var entity = new ClassroomEntity
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Building = request.Building.Trim(),
            Capacity = request.Capacity,
            Type = request.Type.Trim(),
            Status = ClassroomStatuses.Available
        };

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        context.Classrooms.Add(entity);
        await context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Classroom created: {Operation} {Result} ClassroomId={ClassroomId} Name={Name} Capacity={Capacity}",
            "CreateClassroom", "Success", entity.Id, entity.Name, entity.Capacity);

        return entity.ToDto();
    }

    public async Task<ClassroomDto> UpdateClassroomAsync(
        Guid classroomId,
        UpdateClassroomRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(request.Name, request.Building, request.Capacity, request.Type);

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await FindRequiredAsync(context, classroomId, "UpdateClassroom", cancellationToken);

        entity.Name = request.Name.Trim();
        entity.Building = request.Building.Trim();
        entity.Capacity = request.Capacity;
        entity.Type = request.Type.Trim();

        await context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Classroom updated: {Operation} {Result} ClassroomId={ClassroomId}",
            "UpdateClassroom", "Success", classroomId);

        return entity.ToDto();
    }

    public async Task<ClassroomDto> SetClassroomStatusAsync(
        Guid classroomId,
        string status,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!ClassroomStatuses.IsValid(status))
        {
            _logger.LogWarning(
                "Classroom status rejected: {Operation} {Result} ClassroomId={ClassroomId} ErrorCode={ErrorCode}",
                "SetClassroomStatus", "Rejected", classroomId, ErrorCodes.InvalidClassroomStatus);
            throw new ContractOperationException(ErrorCodes.InvalidClassroomStatus);
        }

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await FindRequiredAsync(context, classroomId, "SetClassroomStatus", cancellationToken);

        entity.Status = status;
        await context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Classroom status changed: {Operation} {Result} ClassroomId={ClassroomId} Status={Status}",
            "SetClassroomStatus", "Success", classroomId, status);

        return entity.ToDto();
    }

    private async Task<ClassroomEntity> FindRequiredAsync(
        ClassroomsDbContext context,
        Guid classroomId,
        string operation,
        CancellationToken cancellationToken)
    {
        var entity = await context.Classrooms
            .FirstOrDefaultAsync(classroom => classroom.Id == classroomId, cancellationToken);

        if (entity is not null)
        {
            return entity;
        }

        _logger.LogWarning(
            "Classroom lookup rejected: {Operation} {Result} ClassroomId={ClassroomId} ErrorCode={ErrorCode}",
            operation, "Rejected", classroomId, ErrorCodes.ClassroomNotFound);
        throw new ContractOperationException(ErrorCodes.ClassroomNotFound);
    }

    private static void Validate(string name, string building, int capacity, string type)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 64 ||
            string.IsNullOrWhiteSpace(building) || building.Trim().Length > 64 ||
            string.IsNullOrWhiteSpace(type) || type.Trim().Length > 64 ||
            capacity <= 0)
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }
    }
}
