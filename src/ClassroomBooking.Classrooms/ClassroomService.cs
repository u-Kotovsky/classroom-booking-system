using System.Data;
using ClassroomBooking.Classrooms.Data;
using ClassroomBooking.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace ClassroomBooking.Classrooms;

public sealed class ClassroomService : IClassroomService
{
    private readonly IDbContextFactory<ClassroomsDbContext> _contextFactory;
    private readonly IScheduleQueryService _scheduleQueryService;
    private readonly ILogger<ClassroomService> _logger;

    public ClassroomService(
        IDbContextFactory<ClassroomsDbContext> contextFactory,
        IScheduleQueryService scheduleQueryService,
        ILogger<ClassroomService> logger)
    {
        _contextFactory = contextFactory;
        _scheduleQueryService = scheduleQueryService;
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

            if (!string.IsNullOrWhiteSpace(filter.Equipment))
            {
                var equipment = filter.Equipment.Trim();
                query = query.Where(item =>
                    EF.Functions.Like(item.Equipment, $"%{equipment}%"));
            }

            var startTime = ContractTime.ToUtc(filter.StartTime);
            var endTime = ContractTime.ToUtc(filter.EndTime);

            if (startTime.HasValue != endTime.HasValue)
            {
                throw new ContractOperationException(ErrorCodes.InvalidRequest);
            }

            if (startTime.HasValue && endTime.HasValue)
            {
                if (!ContractTime.IsValidInterval(startTime.Value, endTime.Value))
                {
                    throw new ContractOperationException(ErrorCodes.InvalidTimeInterval);
                }

                query = query.Where(item => item.Status == ClassroomStatuses.Available);

                var busyClassroomIds = await _scheduleQueryService.GetBusyClassroomIdsAsync(
                    startTime.Value,
                    endTime.Value,
                    cancellationToken);

                if (busyClassroomIds.Count > 0)
                {
                    query = query.Where(item => !busyClassroomIds.Contains(item.Id));
                }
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
        var name = ClassroomNameNormalizer.Normalize(request.Name);
        var building = ClassroomNameNormalizer.Normalize(request.Building);
        Validate(name, building, request.Capacity, request.Type, request.Equipment);

        var entity = new ClassroomEntity
        {
            Id = Guid.NewGuid(),
            Name = name,
            NameKey = ClassroomNameNormalizer.ToKey(name),
            Building = building,
            BuildingKey = ClassroomNameNormalizer.ToKey(building),
            Capacity = request.Capacity,
            Type = request.Type.Trim(),
            Status = ClassroomStatuses.Available,
            Equipment = request.Equipment?.Trim() ?? string.Empty
        };

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        context.Classrooms.Add(entity);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new ContractOperationException(ErrorCodes.ClassroomAlreadyExists);
        }

        _logger.LogInformation(
            "Classroom created: {Operation} {Result} ClassroomId={ClassroomId} Name={Name} Capacity={Capacity}",
            "CreateClassroom", "Success", entity.Id, entity.Name, entity.Capacity);

        return entity.ToDto();
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };

    public async Task<ClassroomDto> UpdateClassroomAsync(
        Guid classroomId,
        UpdateClassroomRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = ClassroomNameNormalizer.Normalize(request.Name);
        var building = ClassroomNameNormalizer.Normalize(request.Building);
        Validate(name, building, request.Capacity, request.Type, request.Equipment);

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await FindRequiredAsync(context, classroomId, "UpdateClassroom", cancellationToken);

        entity.Name = name;
        entity.NameKey = ClassroomNameNormalizer.ToKey(name);
        entity.Building = building;
        entity.BuildingKey = ClassroomNameNormalizer.ToKey(building);
        entity.Capacity = request.Capacity;
        entity.Type = request.Type.Trim();
        entity.Equipment = request.Equipment?.Trim() ?? string.Empty;

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new ContractOperationException(ErrorCodes.ClassroomAlreadyExists);
        }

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
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            CancellationToken.None);
        try
        {
            // Блокируем строку аудитории (FOR UPDATE), чтобы смена состояния
            // сериализовалась с подтверждением бронирования (ADR-004).
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"Classrooms\" WHERE \"Id\" = {classroomId} FOR UPDATE",
                CancellationToken.None);

            if (status is ClassroomStatuses.Maintenance or ClassroomStatuses.Unavailable &&
                await _scheduleQueryService.HasActiveSlotsAsync(classroomId, DateTime.UtcNow, CancellationToken.None))
            {
                _logger.LogWarning(
                    "Classroom status rejected: {Operation} {Result} ClassroomId={ClassroomId} ErrorCode={ErrorCode}",
                    "SetClassroomStatus", "Rejected", classroomId, ErrorCodes.ClassroomUnavailable);
                throw new ContractOperationException(ErrorCodes.ClassroomUnavailable);
            }

            var entity = await FindRequiredAsync(context, classroomId, "SetClassroomStatus", CancellationToken.None);
            entity.Status = status;
            await context.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);

            _logger.LogInformation(
                "Classroom status changed: {Operation} {Result} ClassroomId={ClassroomId} Status={Status}",
                "SetClassroomStatus", "Success", classroomId, status);
            return entity.ToDto();
        }
        catch (ContractOperationException)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (PostgresException exception) when (exception.SqlState is "40001" or "40P01")
        {
            _logger.LogWarning(
                "Classroom status change conflict: {Operation} {Result} ClassroomId={ClassroomId} ErrorCode={ErrorCode}",
                "SetClassroomStatus", "Rejected", classroomId, ErrorCodes.ConcurrencyConflict);
            throw new ContractOperationException(ErrorCodes.ConcurrencyConflict);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Classroom status change failed: {Operation} {Result} ClassroomId={ClassroomId} ErrorCode={ErrorCode}",
                "SetClassroomStatus", "Failed", classroomId, ErrorCodes.InternalError);
            throw new ContractOperationException(ErrorCodes.InternalError);
        }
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

    private static void Validate(
        string name,
        string building,
        int capacity,
        string type,
        string? equipment)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 64 ||
            string.IsNullOrWhiteSpace(building) || building.Trim().Length > 64 ||
            string.IsNullOrWhiteSpace(type) || type.Trim().Length > 64 ||
            capacity <= 0 ||
            (equipment is not null && equipment.Trim().Length > 512))
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }
    }
}
