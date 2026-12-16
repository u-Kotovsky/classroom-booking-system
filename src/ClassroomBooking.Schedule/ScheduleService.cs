using System.Data;
using System.Data.Common;
using ClassroomBooking.Contracts;
using ClassroomBooking.Schedule.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace ClassroomBooking.Schedule;

public sealed class ScheduleService :
    IScheduleConflictService,
    IScheduleReservationService,
    IScheduleReleaseService,
    IScheduleQueryService,
    IScheduleBlockService
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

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

        var start = ContractTime.ToUtc(request.StartTime);
        var end = ContractTime.ToUtc(request.EndTime);
        var normalized = request with { StartTime = start, EndTime = end };

        if (!ContractTime.IsValidInterval(start, end))
        {
            LogAvailabilityRejection(normalized, ErrorCodes.InvalidTimeInterval);
            return new CheckAvailabilityResult(false, ErrorCodes.InvalidTimeInterval);
        }

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var conflict = await HasConflictAsync(context, normalized.ClassroomId, start, end, null, cancellationToken);
        if (conflict)
        {
            LogAvailabilityRejection(normalized, ErrorCodes.ScheduleConflict);
            return new CheckAvailabilityResult(false, ErrorCodes.ScheduleConflict);
        }

        _logger.LogInformation(
            "Schedule availability checked: {Operation} {Result} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "CheckAvailability", "Allowed", request.ClassroomId, start, end);
        return new CheckAvailabilityResult(true, null);
    }

    public async Task<IReadOnlyCollection<Guid>> GetBusyClassroomIdsAsync(
        DateTime startTime,
        DateTime endTime,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var start = ContractTime.ToUtc(startTime);
        var end = ContractTime.ToUtc(endTime);

        if (!ContractTime.IsValidInterval(start, end))
        {
            throw new ContractOperationException(ErrorCodes.InvalidTimeInterval);
        }

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var ids = await context.Slots
            .AsNoTracking()
            .Where(slot => slot.Status != SlotStatuses.Free)
            .Where(slot => slot.StartTime < end && start < slot.EndTime)
            .Select(slot => slot.ClassroomId)
            .Distinct()
            .ToListAsync(cancellationToken);

        _logger.LogInformation(
            "Busy classrooms read: {Operation} {Result} StartTime={StartTime} EndTime={EndTime} ClassroomCount={ClassroomCount}",
            "GetBusyClassroomIds",
            "Success",
            start,
            end,
            ids.Count);

        return ids;
    }

    public async Task<IReadOnlyList<ScheduleSlotDto>> GetClassroomSlotsAsync(
        Guid classroomId,
        DateTime? rangeStart = null,
        DateTime? rangeEnd = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var from = ContractTime.ToUtc(rangeStart);
        var to = ContractTime.ToUtc(rangeEnd);

        if (from.HasValue != to.HasValue)
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }
        if (from is DateTime rangeFrom && to is DateTime rangeTo &&
            !ContractTime.IsValidInterval(rangeFrom, rangeTo))
        {
            throw new ContractOperationException(ErrorCodes.InvalidTimeInterval);
        }

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var slots = await context.Slots
            .AsNoTracking()
            .Where(slot => slot.ClassroomId == classroomId && slot.Status != SlotStatuses.Free)
            .Where(slot => from == null || slot.EndTime > from)
            .Where(slot => to == null || slot.StartTime < to)
            .OrderBy(slot => slot.StartTime)
            .ToListAsync(cancellationToken);

        _logger.LogInformation(
            "Schedule read: {Operation} {Result} ClassroomId={ClassroomId} SlotCount={SlotCount}",
            "GetClassroomSlots", "Success", classroomId, slots.Count);
        return slots.Select(slot => slot.ToDto()).ToList();
    }

    public async Task<bool> HasActiveSlotsAsync(
    Guid classroomId,
    DateTime moment,
    CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = ContractTime.ToUtc(moment);
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Slots.AnyAsync(slot =>
            slot.ClassroomId == classroomId &&
            slot.Status != SlotStatuses.Free &&
            slot.EndTime > now,
            cancellationToken);
    }

    public Task<ScheduleSlotDto> ReserveSlotAsync(
        ReserveSlotRequest request,
        DbTransaction? transaction = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(request);

        return transaction is not null
            ? ReserveCoreAsync(normalized, transaction, cancellationToken)
            : ExecuteWithRetryAsync(
                () => ReserveCoreAsync(normalized, null, cancellationToken),
                "ReserveSlot",
                cancellationToken);
    }

    public Task<ReleaseSlotResult> ReleaseSlotAsync(
        ReleaseSlotRequest request,
        DbTransaction? transaction = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = request with
        {
            StartTime = ContractTime.ToUtc(request.StartTime),
            EndTime = ContractTime.ToUtc(request.EndTime)
        };

        return transaction is not null
            ? ReleaseCoreAsync(normalized, transaction, cancellationToken)
            : ExecuteWithRetryAsync(
                () => ReleaseCoreAsync(normalized, null, cancellationToken),
                "ReleaseSlot",
                cancellationToken);
    }

    private async Task<ScheduleSlotDto> ReserveCoreAsync(
        ReserveSlotRequest request,
        DbTransaction? externalTransaction,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.BookingId == Guid.Empty || request.ClassroomId == Guid.Empty)
        {
            LogReservationRejection(request, ErrorCodes.InvalidRequest);
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        if (!ContractTime.IsValidInterval(request.StartTime, request.EndTime))
        {
            LogReservationRejection(request, ErrorCodes.InvalidTimeInterval);
            throw new ContractOperationException(ErrorCodes.InvalidTimeInterval);
        }

        if (externalTransaction is not null)
        {
            await using var externalContext = ScheduleDbContext.CreateForConnection(externalTransaction.Connection!);
            externalContext.Database.UseTransaction(externalTransaction);

            try
            {
                var (externalDto, externalMode) = await ReserveInContextAsync(externalContext, request, cancellationToken);
                await SaveReservationAsync(externalContext, request, cancellationToken);

                LogReservationSuccess(request, externalDto.Id, externalMode);

                return externalDto;
            }
            catch (Exception exception) when (IsBusy(exception))
            {
                _logger.LogError(
                    exception,
                    "Schedule operation failed: {Operation} {Result} ErrorCode={ErrorCode}",
                    "ReserveSlot",
                    "Failed",
                    ErrorCodes.StorageBusy);

                throw new ContractOperationException(ErrorCodes.StorageBusy);
            }
        }

        await using var ownedContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var ownedTransaction = await ownedContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var (ownedDto, ownedMode) = await ReserveInContextAsync(ownedContext, request, cancellationToken);

        await SaveReservationAsync(ownedContext, request, cancellationToken);
        await ownedTransaction.CommitAsync(cancellationToken);

        LogReservationSuccess(request, ownedDto.Id, ownedMode);

        return ownedDto;
    }

    private async Task SaveReservationAsync(
        ScheduleDbContext context,
        ReserveSlotRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (FindPostgresException(exception)
            is { SqlState: "23505" or "23P01" or "23503" })
        {
            var pg = FindPostgresException(exception)!;
            var errorCode = pg.SqlState == "23503"
                ? MapForeignKeyError(pg)
                : ErrorCodes.SlotAlreadyReserved;
            LogReservationRejection(request, errorCode);
            throw new ContractOperationException(errorCode);
        }
    }

    private async Task<(ScheduleSlotDto Dto, string Mode)> ReserveInContextAsync(
        ScheduleDbContext context,
        ReserveSlotRequest request,
        CancellationToken cancellationToken)
    {
        var existing = await context.Slots
            .FirstOrDefaultAsync(slot => slot.BookingId == request.BookingId, cancellationToken);

        if (existing is not null)
        {
            if (existing.ClassroomId != request.ClassroomId ||
                existing.StartTime != request.StartTime ||
                existing.EndTime != request.EndTime)
            {
                LogReservationRejection(request, ErrorCodes.SlotAlreadyReserved);
                throw new ContractOperationException(ErrorCodes.SlotAlreadyReserved);
            }

            if (existing.Status == SlotStatuses.Booked)
            {
                return (existing.ToDto(), "Reused");
            }

            if (await HasConflictAsync(
                    context,
                    request.ClassroomId,
                    request.StartTime,
                    request.EndTime,
                    existing.Id,
                    cancellationToken))
            {
                LogReservationRejection(request, ErrorCodes.SlotAlreadyReserved);
                throw new ContractOperationException(ErrorCodes.SlotAlreadyReserved);
            }

            existing.Status = SlotStatuses.Booked;
            return (existing.ToDto(), "Restored");
        }

        if (await HasConflictAsync(
                context,
                request.ClassroomId,
                request.StartTime,
                request.EndTime,
                null,
                cancellationToken))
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

        return (entity.ToDto(), "Created");
    }

    private async Task<ReleaseSlotResult> ReleaseCoreAsync(
        ReleaseSlotRequest request,
        DbTransaction? externalTransaction,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!ContractTime.IsValidInterval(request.StartTime, request.EndTime))
        {
            LogReleaseRejection(request, ErrorCodes.InvalidTimeInterval);
            return new ReleaseSlotResult(false, ErrorCodes.InvalidTimeInterval);
        }

        var reconcileByBookingId = externalTransaction is not null;

        if (externalTransaction is not null)
        {
            await using var externalContext = ScheduleDbContext.CreateForConnection(externalTransaction.Connection!);
            externalContext.Database.UseTransaction(externalTransaction);

            try
            {
                return await ReleaseInContextAsync(
                    externalContext,
                    request,
                    reconcileByBookingId,
                    cancellationToken);
            }
            catch (Exception exception) when (IsBusy(exception))
            {
                _logger.LogError(
                    exception,
                    "Schedule operation failed: {Operation} {Result} ErrorCode={ErrorCode}",
                    "ReleaseSlot",
                    "Failed",
                    ErrorCodes.StorageBusy);

                throw new ContractOperationException(ErrorCodes.StorageBusy);
            }
        }

        await using var ownedContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var ownedTransaction = await ownedContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var result = await ReleaseInContextAsync(
            ownedContext,
            request,
            reconcileByBookingId,
            cancellationToken);

        await ownedTransaction.CommitAsync(cancellationToken);

        return result;
    }

    private async Task<ReleaseSlotResult> ReleaseInContextAsync(
        ScheduleDbContext context,
        ReleaseSlotRequest request,
        bool reconcileByBookingId,
        CancellationToken cancellationToken)
    {
        var slot = await context.Slots
            .FirstOrDefaultAsync(item => item.BookingId == request.BookingId, cancellationToken);

        if (slot is null)
        {
            _logger.LogWarning(
                "Schedule release idempotent: {Operation} {Result} BookingId={BookingId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
                "ReleaseSlot",
                "Success",
                request.BookingId,
                request.ClassroomId,
                request.StartTime,
                request.EndTime);

            return new ReleaseSlotResult(true, null);
        }

        var intervalMismatch =
            slot.ClassroomId != request.ClassroomId ||
            slot.StartTime != request.StartTime ||
            slot.EndTime != request.EndTime;

        if (intervalMismatch && !reconcileByBookingId)
        {
            LogReleaseRejection(request, ErrorCodes.SlotNotReserved);
            return new ReleaseSlotResult(false, ErrorCodes.SlotNotReserved);
        }

        if (intervalMismatch)
        {
            _logger.LogError(
                "Schedule release mismatch reconciled: {Operation} {Result} BookingId={BookingId} SlotId={SlotId} ExpectedClassroomId={ExpectedClassroomId} ExpectedStartTime={ExpectedStartTime} ExpectedEndTime={ExpectedEndTime}",
                "ReleaseSlot",
                "Reconciled",
                request.BookingId,
                slot.Id,
                request.ClassroomId,
                request.StartTime,
                request.EndTime);
        }

        if (slot.Status == SlotStatuses.Free)
        {
            _logger.LogInformation(
                "Schedule release idempotent: {Operation} {Result} BookingId={BookingId} SlotId={SlotId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
                "ReleaseSlot",
                "Success",
                request.BookingId,
                slot.Id,
                request.ClassroomId,
                request.StartTime,
                request.EndTime);

            return new ReleaseSlotResult(true, null);
        }

        slot.Status = SlotStatuses.Free;
        await context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Schedule slot released: {Operation} {Result} BookingId={BookingId} SlotId={SlotId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "ReleaseSlot",
            "Success",
            request.BookingId,
            slot.Id,
            request.ClassroomId,
            request.StartTime,
            request.EndTime);

        return new ReleaseSlotResult(true, null);
    }

    public Task<ScheduleSlotDto> BlockSlotAsync(
        BlockSlotRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalized = request with
        {
            StartTime = ContractTime.ToUtc(request.StartTime),
            EndTime = ContractTime.ToUtc(request.EndTime)
        };

        return ExecuteWithRetryAsync(
            () => BlockCoreAsync(normalized, cancellationToken),
            "BlockSlot",
            cancellationToken);
    }

    public async Task UnblockSlotAsync(
        Guid classroomId,
        Guid slotId,
        CancellationToken cancellationToken = default)
    {
        await ExecuteWithRetryAsync(
            async () =>
            {
                await UnblockCoreAsync(classroomId, slotId, cancellationToken);
                return true;
            },
            "UnblockSlot",
            cancellationToken);
    }

    private async Task<ScheduleSlotDto> BlockCoreAsync(
        BlockSlotRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.ClassroomId == Guid.Empty)
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        if (!ContractTime.IsValidInterval(request.StartTime, request.EndTime))
        {
            LogBlockRejection(request, ErrorCodes.InvalidTimeInterval);
            throw new ContractOperationException(ErrorCodes.InvalidTimeInterval);
        }

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        if (await HasConflictAsync(
            context,
            request.ClassroomId,
            request.StartTime,
            request.EndTime,
            null,
            cancellationToken))
        {
            LogBlockRejection(request, ErrorCodes.ScheduleConflict);
            throw new ContractOperationException(ErrorCodes.ScheduleConflict);
        }

        var entity = new ScheduleSlotEntity
        {
            Id = Guid.NewGuid(),
            BookingId = null,
            ClassroomId = request.ClassroomId,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Status = SlotStatuses.Blocked
        };

        context.Slots.Add(entity);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (FindPostgresException(exception)
            is { SqlState: "23505" or "23P01" or "23503" })
        {
            var pg = FindPostgresException(exception)!;
            var errorCode = pg.SqlState == "23503"
                ? MapForeignKeyError(pg)
                : ErrorCodes.ScheduleConflict;
            LogBlockRejection(request, errorCode);
            throw new ContractOperationException(errorCode);
        }

        _logger.LogInformation(
            "Schedule block created: {Operation} {Result} ClassroomId={ClassroomId} SlotId={SlotId} StartTime={StartTime} EndTime={EndTime}",
            "BlockSlot",
            "Success",
            request.ClassroomId,
            entity.Id,
            request.StartTime,
            request.EndTime);

        return entity.ToDto();
    }

    private async Task UnblockCoreAsync(
    Guid classroomId,
    Guid slotId,
    CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (classroomId == Guid.Empty || slotId == Guid.Empty)
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var slot = await context.Slots
            .FirstOrDefaultAsync(item => item.Id == slotId, cancellationToken);

        if (slot is null || slot.Status == SlotStatuses.Free)
        {
            _logger.LogInformation(
                "Schedule block already released: {Operation} {Result} ClassroomId={ClassroomId} SlotId={SlotId}",
                "UnblockSlot",
                "Success",
                classroomId,
                slotId);

            return;
        }

        if (slot.ClassroomId != classroomId || slot.Status != SlotStatuses.Blocked)
        {
            _logger.LogWarning(
                "Schedule unblock rejected: {Operation} {Result} ClassroomId={ClassroomId} SlotId={SlotId} ErrorCode={ErrorCode}",
                "UnblockSlot",
                "Rejected",
                classroomId,
                slotId,
                ErrorCodes.SlotNotReserved);

            throw new ContractOperationException(ErrorCodes.SlotNotReserved);
        }

        context.Slots.Remove(slot);

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Schedule block released: {Operation} {Result} ClassroomId={ClassroomId} SlotId={SlotId}",
            "UnblockSlot",
            "Success",
            classroomId,
            slotId);
    }

    private static ReserveSlotRequest Normalize(ReserveSlotRequest request) => request with
    {
        StartTime = ContractTime.ToUtc(request.StartTime),
        EndTime = ContractTime.ToUtc(request.EndTime)
    };

    private static Task<bool> HasConflictAsync(
        ScheduleDbContext context,
        Guid classroomId,
        DateTime start,
        DateTime end,
        Guid? excludedSlotId,
        CancellationToken cancellationToken) =>
        context.Slots.AnyAsync(
            slot => slot.ClassroomId == classroomId
                && slot.Status != SlotStatuses.Free
                && (excludedSlotId == null || slot.Id != excludedSlotId)
                && slot.StartTime < end
                && start < slot.EndTime,
            cancellationToken);

    private async Task<T> ExecuteWithRetryAsync<T>(
        Func<Task<T>> operation,
        string operationName,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await operation();
            }
            catch (Exception exception) when (IsBusy(exception))
            {
                if (attempt >= MaxAttempts)
                {
                    _logger.LogError(
                        exception,
                        "Schedule operation failed: {Operation} {Result} Attempt={Attempt} ErrorCode={ErrorCode}",
                        operationName, "Failed", attempt, ErrorCodes.StorageBusy);
                    throw new ContractOperationException(ErrorCodes.StorageBusy);
                }

                _logger.LogWarning(
                    "Schedule operation retried: {Operation} {Result} Attempt={Attempt} ErrorCode={ErrorCode}",
                    operationName, "Retried", attempt, "SERIALIZATION_FAILURE");
                await Task.Delay(RetryDelay * attempt, cancellationToken);
            }
        }
    }

    private static PostgresException? FindPostgresException(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgresException)
            {
                return postgresException;
            }
        }
        return null;
    }

    private static bool IsBusy(Exception exception) =>
        FindPostgresException(exception) is { SqlState: "40001" or "40P01" or "55P03" };

    private static string MapForeignKeyError(PostgresException exception) =>
    exception.ConstraintName switch
    {
        "FK_ScheduleSlots_Classrooms" => ErrorCodes.ClassroomNotFound,
        "FK_ScheduleSlots_Bookings" => ErrorCodes.BookingNotFound,
        _ => ErrorCodes.InternalError
    };

    private void LogReservationSuccess(ReserveSlotRequest request, Guid slotId, string mode)
    {
        _logger.LogInformation(
            "Schedule reservation {Mode}: {Operation} {Result} BookingId={BookingId} SlotId={SlotId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            mode, "ReserveSlot", "Success", request.BookingId, slotId, request.ClassroomId, request.StartTime, request.EndTime);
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

    private void LogBlockRejection(BlockSlotRequest request, string errorCode)
    {
        _logger.LogWarning(
            "Schedule block rejected: {Operation} {Result} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime} ErrorCode={ErrorCode}",
            "BlockSlot",
            "Rejected",
            request.ClassroomId,
            request.StartTime,
            request.EndTime,
            errorCode);
    }
}
