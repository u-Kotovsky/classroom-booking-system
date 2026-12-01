using System.Data;
using ClassroomBooking.Contracts;
using ClassroomBooking.Schedule.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClassroomBooking.Schedule;

public sealed class ScheduleService :
    IScheduleConflictService,
    IScheduleReservationService,
    IScheduleReleaseService,
    IScheduleQueryService
{
    private readonly IDbContextFactory<ScheduleDbContext> _contextFactory;
    private readonly ILogger<ScheduleService> _logger;

    public ScheduleService(
        IDbContextFactory<ScheduleDbContext> contextFactory,
        ILogger<ScheduleService> logger)
    {
        _contextFactory = contextFactory;
        _logger = logger;
    }

    public async Task<CheckAvailabilityResult> CheckAvailabilityAsync(
        CheckAvailabilityRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.EndTime <= request.StartTime)
        {
            LogAvailabilityRejection(request, ErrorCodes.InvalidTimeInterval);
            return new CheckAvailabilityResult(false, ErrorCodes.InvalidTimeInterval);
        }

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var conflict = await context.Slots
            .AsNoTracking()
            .AnyAsync(
                slot => slot.ClassroomId == request.ClassroomId
                    && slot.Status != SlotStatuses.Free
                    && slot.StartTime < request.EndTime
                    && request.StartTime < slot.EndTime,
                cancellationToken);

        if (conflict)
        {
            LogAvailabilityRejection(request, ErrorCodes.ScheduleConflict);
            return new CheckAvailabilityResult(false, ErrorCodes.ScheduleConflict);
        }

        _logger.LogInformation(
            "Schedule availability checked: {Operation} {Result} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "CheckAvailability", "Allowed", request.ClassroomId, request.StartTime, request.EndTime);

        return new CheckAvailabilityResult(true, null);
    }

    public async Task<IReadOnlyList<ScheduleSlotDto>> GetClassroomSlotsAsync(
        Guid classroomId,
        DateTime? rangeStart = null,
        DateTime? rangeEnd = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var slots = await context.Slots
            .AsNoTracking()
            .Where(slot => slot.ClassroomId == classroomId && slot.Status != SlotStatuses.Free)
            .Where(slot => rangeStart == null || slot.EndTime > rangeStart)
            .Where(slot => rangeEnd == null || slot.StartTime < rangeEnd)
            .OrderBy(slot => slot.StartTime)
            .ToListAsync(cancellationToken);

        _logger.LogInformation(
            "Schedule read: {Operation} {Result} ClassroomId={ClassroomId} SlotCount={SlotCount}",
            "GetClassroomSlots", "Success", classroomId, slots.Count);

        return slots.Select(slot => slot.ToDto()).ToList();
    }

    public async Task<ScheduleSlotDto> ReserveSlotAsync(
        ReserveSlotRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.EndTime <= request.StartTime)
        {
            LogReservationRejection(request, ErrorCodes.InvalidTimeInterval);
            throw new ContractOperationException(ErrorCodes.InvalidTimeInterval);
        }

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var existing = await context.Slots
            .FirstOrDefaultAsync(slot => slot.BookingId == request.BookingId, cancellationToken);

        if (existing is not null)
        {
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Schedule reservation reused: {Operation} {Result} BookingId={BookingId} SlotId={SlotId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
                "ReserveSlot", "Success", request.BookingId, existing.Id, request.ClassroomId, request.StartTime, request.EndTime);

            return existing.ToDto();
        }

        var conflict = await context.Slots.AnyAsync(
            slot => slot.ClassroomId == request.ClassroomId
                && slot.Status != SlotStatuses.Free
                && slot.StartTime < request.EndTime
                && request.StartTime < slot.EndTime,
            cancellationToken);

        if (conflict)
        {
            LogReservationRejection(request, ErrorCodes.SlotAlreadyReserved);
            throw new ContractOperationException(ErrorCodes.SlotAlreadyReserved);
        }

        var entity = new ScheduleSlotEntity
        {
            Id = Guid.NewGuid(),
            BookingId = request.BookingId,
            ClassroomId = request.ClassroomId,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Status = SlotStatuses.Booked
        };

        context.Slots.Add(entity);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            LogReservationRejection(request, ErrorCodes.SlotAlreadyReserved);
            throw new ContractOperationException(ErrorCodes.SlotAlreadyReserved);
        }

        _logger.LogInformation(
            "Schedule reservation created: {Operation} {Result} BookingId={BookingId} SlotId={SlotId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "ReserveSlot", "Success", request.BookingId, entity.Id, request.ClassroomId, request.StartTime, request.EndTime);

        return entity.ToDto();
    }

    public async Task<ReleaseSlotResult> ReleaseSlotAsync(
        ReleaseSlotRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.EndTime <= request.StartTime)
        {
            LogReleaseRejection(request, ErrorCodes.InvalidTimeInterval);
            return new ReleaseSlotResult(false, ErrorCodes.InvalidTimeInterval);
        }

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database
            .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var slot = await context.Slots
            .FirstOrDefaultAsync(item => item.BookingId == request.BookingId, cancellationToken);

        if (slot is null)
        {
            LogReleaseRejection(request, ErrorCodes.SlotNotReserved);
            return new ReleaseSlotResult(false, ErrorCodes.SlotNotReserved);
        }

        if (slot.Status == SlotStatuses.Free)
        {
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Schedule release idempotent: {Operation} {Result} BookingId={BookingId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
                "ReleaseSlot", "Success", request.BookingId, request.ClassroomId, request.StartTime, request.EndTime);

            return new ReleaseSlotResult(true, null);
        }

        slot.Status = SlotStatuses.Free;
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Schedule slot released: {Operation} {Result} BookingId={BookingId} SlotId={SlotId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "ReleaseSlot", "Success", request.BookingId, slot.Id, request.ClassroomId, request.StartTime, request.EndTime);

        return new ReleaseSlotResult(true, null);
    }

    private void LogAvailabilityRejection(CheckAvailabilityRequest request, string errorCode)
    {
        _logger.LogWarning(
            "Schedule availability rejected: {Operation} {Result} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime} ErrorCode={ErrorCode}",
            "CheckAvailability", "Rejected", request.ClassroomId, request.StartTime, request.EndTime, errorCode);
    }

    private void LogReservationRejection(ReserveSlotRequest request, string errorCode)
    {
        _logger.LogWarning(
            "Schedule reservation rejected: {Operation} {Result} BookingId={BookingId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime} ErrorCode={ErrorCode}",
            "ReserveSlot", "Rejected", request.BookingId, request.ClassroomId, request.StartTime, request.EndTime, errorCode);
    }

    private void LogReleaseRejection(ReleaseSlotRequest request, string errorCode)
    {
        _logger.LogWarning(
            "Schedule release rejected: {Operation} {Result} BookingId={BookingId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime} ErrorCode={ErrorCode}",
            "ReleaseSlot", "Rejected", request.BookingId, request.ClassroomId, request.StartTime, request.EndTime, errorCode);
    }
}
