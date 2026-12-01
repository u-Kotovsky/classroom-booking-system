using System.Collections.Concurrent;
using ClassroomBooking.Contracts;
using Microsoft.Extensions.Logging;

namespace ClassroomBooking.Classrooms;

public sealed class ClassroomService : IClassroomService
{
    private readonly ConcurrentDictionary<Guid, ClassroomDto> _classrooms = new();
    private readonly ILogger<ClassroomService> _logger;

    public ClassroomService(ILogger<ClassroomService> logger)
    {
        _logger = logger;
        Seed(
            new ClassroomDto(Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c3f"), "А-101", "Корпус А", 30, "Лекционная", ClassroomStatuses.Available),
            new ClassroomDto(Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c40"), "А-205", "Корпус А", 15, "Семинарная", ClassroomStatuses.Available),
            new ClassroomDto(Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c41"), "Б-310", "Корпус Б", 20, "Компьютерный класс", ClassroomStatuses.Available),
            new ClassroomDto(Guid.Parse("a3f1c8e2-5b7d-4e9a-8f2c-1d6e4a9b0c42"), "Б-102", "Корпус Б", 25, "Лабораторная", ClassroomStatuses.Maintenance));
    }

    public Task<IReadOnlyList<ClassroomDto>> GetClassroomsAsync(
        ClassroomFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var query = _classrooms.Values.AsEnumerable();

        if (filter is not null)
        {
            if (!string.IsNullOrWhiteSpace(filter.Building))
            {
                query = query.Where(c => c.Building == filter.Building);
            }

            if (!string.IsNullOrWhiteSpace(filter.Type))
            {
                query = query.Where(c => c.Type == filter.Type);
            }

            if (filter.MinCapacity is int minCapacity)
            {
                query = query.Where(c => c.Capacity >= minCapacity);
            }

            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                query = query.Where(c => c.Status == filter.Status);
            }
        }

        IReadOnlyList<ClassroomDto> result = query
            .OrderBy(c => c.Building)
            .ThenBy(c => c.Name)
            .ToList();

        return Task.FromResult(result);
    }

    public Task<ClassroomDto?> GetClassroomAsync(
        Guid classroomId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_classrooms.TryGetValue(classroomId, out var classroom) ? classroom : null);
    }

    public Task<ClassroomDto> CreateClassroomAsync(
        CreateClassroomRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(request.Name, request.Building, request.Capacity, request.Type);

        var classroom = new ClassroomDto(
            Guid.NewGuid(),
            request.Name.Trim(),
            request.Building.Trim(),
            request.Capacity,
            request.Type.Trim(),
            ClassroomStatuses.Available);

        _classrooms[classroom.Id] = classroom;

        _logger.LogInformation(
            "Classroom created: {Operation} {Result} ClassroomId={ClassroomId} Name={Name} Capacity={Capacity}",
            "CreateClassroom", "Success", classroom.Id, classroom.Name, classroom.Capacity);

        return Task.FromResult(classroom);
    }

    public Task<ClassroomDto> UpdateClassroomAsync(
        Guid classroomId,
        UpdateClassroomRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var existing = GetRequired(classroomId);
        Validate(request.Name, request.Building, request.Capacity, request.Type);

        var updated = existing with
        {
            Name = request.Name.Trim(),
            Building = request.Building.Trim(),
            Capacity = request.Capacity,
            Type = request.Type.Trim()
        };

        _classrooms[classroomId] = updated;

        _logger.LogInformation(
            "Classroom updated: {Operation} {Result} ClassroomId={ClassroomId}",
            "UpdateClassroom", "Success", classroomId);

        return Task.FromResult(updated);
    }

    public Task<ClassroomDto> SetClassroomStatusAsync(
        Guid classroomId,
        string status,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var existing = GetRequired(classroomId);

        if (!ClassroomStatuses.IsValid(status))
        {
            _logger.LogWarning(
                "Classroom status rejected: {Operation} {Result} ClassroomId={ClassroomId} ErrorCode={ErrorCode}",
                "SetClassroomStatus", "Rejected", classroomId, ErrorCodes.InvalidClassroomStatus);
            throw new ContractOperationException(ErrorCodes.InvalidClassroomStatus);
        }

        var updated = existing with { Status = status };
        _classrooms[classroomId] = updated;

        _logger.LogInformation(
            "Classroom status changed: {Operation} {Result} ClassroomId={ClassroomId} Status={Status}",
            "SetClassroomStatus", "Success", classroomId, status);

        return Task.FromResult(updated);
    }

    private ClassroomDto GetRequired(Guid classroomId)
    {
        if (_classrooms.TryGetValue(classroomId, out var classroom))
        {
            return classroom;
        }

        _logger.LogWarning(
            "Classroom lookup rejected: {Operation} {Result} ClassroomId={ClassroomId} ErrorCode={ErrorCode}",
            "GetClassroom", "Rejected", classroomId, ErrorCodes.ClassroomNotFound);
        throw new ContractOperationException(ErrorCodes.ClassroomNotFound);
    }

    private static void Validate(string name, string building, int capacity, string type)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            string.IsNullOrWhiteSpace(building) ||
            string.IsNullOrWhiteSpace(type) ||
            capacity <= 0)
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }
    }

    private void Seed(params ClassroomDto[] classrooms)
    {
        foreach (var classroom in classrooms)
        {
            _classrooms[classroom.Id] = classroom;
        }
    }
}
