using System.Data;
using System.Data.Common;
using ClassroomBooking.Bookings.Data;
using ClassroomBooking.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace ClassroomBooking.Bookings;

public sealed class BookingService : IBookingService
{
    private readonly IDbContextFactory<BookingsDbContext> _contextFactory;
    private readonly IScheduleConflictService _conflictService;
    private readonly IScheduleReservationService _reservationService;
    private readonly IScheduleReleaseService _releaseService;
    private readonly IClassroomService _classroomService;
    private readonly IUserService _userService;
    private readonly ILogger<BookingService> _logger;
    private string? _connectionString;

    public BookingService(
        IDbContextFactory<BookingsDbContext> contextFactory,
        IScheduleConflictService conflictService,
        IScheduleReservationService reservationService,
        IScheduleReleaseService releaseService,
        IClassroomService classroomService,
        IUserService userService,
        ILogger<BookingService> logger)
    {
        _contextFactory = contextFactory;
        _conflictService = conflictService;
        _reservationService = reservationService;
        _releaseService = releaseService;
        _classroomService = classroomService;
        _userService = userService;
        _logger = logger;
    }

    public async Task<BookingDto> CreateBookingAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var start = ContractTime.ToUtc(request.StartTime);
        var end = ContractTime.ToUtc(request.EndTime);
        request = request with { StartTime = start, EndTime = end };

        if (!ContractTime.IsValidInterval(start, end))
        {
            LogCreateRejection(request, ErrorCodes.InvalidTimeInterval);
            throw new ContractOperationException(ErrorCodes.InvalidTimeInterval);
        }

        var now = DateTime.UtcNow;
        if (BookingRules.IsExpired(request.EndTime, now))
        {
            LogCreateRejection(request, ErrorCodes.BookingExpired);
            throw new ContractOperationException(ErrorCodes.BookingExpired);
        }
        if (request.EndTime - request.StartTime > BookingRules.MaxDuration ||
            request.StartTime > now.Add(BookingRules.MaxAdvance))
        {
            LogCreateRejection(request, ErrorCodes.InvalidRequest);
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        ValidateRequest(request);

        var user = await _userService.GetUserAsync(request.UserId, cancellationToken);

        if (user is null)
        {
            LogCreateRejection(request, ErrorCodes.UserNotFound);
            throw new ContractOperationException(ErrorCodes.UserNotFound);
        }

        var classroom = await _classroomService.GetClassroomAsync(request.ClassroomId, cancellationToken);

        if (classroom is null)
        {
            LogCreateRejection(request, ErrorCodes.ClassroomNotFound);
            throw new ContractOperationException(ErrorCodes.ClassroomNotFound);
        }

        if (classroom.Status != ClassroomStatuses.Available)
        {
            LogCreateRejection(request, ErrorCodes.ClassroomUnavailable);
            throw new ContractOperationException(ErrorCodes.ClassroomUnavailable);
        }

        var availability = await _conflictService.CheckAvailabilityAsync(
            new CheckAvailabilityRequest(request.ClassroomId, request.StartTime, request.EndTime),
            cancellationToken);

        if (!availability.IsAvailable)
        {
            var errorCode = availability.ErrorCode ?? ErrorCodes.ScheduleConflict;
            LogCreateRejection(request, errorCode);
            throw new ContractOperationException(errorCode);
        }

        var entity = new BookingEntity
        {
            Id = Guid.NewGuid(),
            UserId = request.UserId,
            ClassroomId = request.ClassroomId,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Purpose = request.Purpose.Trim(),
            Status = BookingStatuses.Pending
        };

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        context.Bookings.Add(entity);
        await context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Booking created: {Operation} {Result} BookingId={BookingId} UserId={UserId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "CreateBooking",
            "Success",
            entity.Id,
            entity.UserId,
            entity.ClassroomId,
            entity.StartTime,
            entity.EndTime);

        return entity.ToDto();
    }

    public async Task<BookingDto> ApproveBookingAsync(
        ApproveBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await EnsureAdminAsync(request.AdminId, "ApproveBooking", cancellationToken);

        await using var connection = await OpenSharedConnectionAsync();
        await using var context = BookingsDbContext.CreateForConnection(connection);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            CancellationToken.None);

        try
        {
            await LockBookingAsync(context, request.BookingId, CancellationToken.None);

            var entity = await FindRequiredAsync(
                context,
                request.BookingId,
                "ApproveBooking",
                request.AdminId,
                CancellationToken.None);

            if (entity.Status != BookingStatuses.Pending)
            {
                LogBookingRejection("ApproveBooking", entity.Id, request.AdminId, ErrorCodes.InvalidBookingStatus);
                throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
            }

            if (BookingRules.IsExpired(entity.EndTime, DateTime.UtcNow))
            {
                await UpdateStatusConditionalAsync(
                    context, entity.Id,
                    BookingStatuses.Pending, BookingStatuses.Cancelled,
                    entity.Version, CancellationToken.None);
                await transaction.CommitAsync(CancellationToken.None);
                _logger.LogWarning(
                    "Booking expired: {Operation} {Result} BookingId={BookingId} AdminId={AdminId} ErrorCode={ErrorCode}",
                    "ApproveBooking", "Cancelled", entity.Id, request.AdminId, ErrorCodes.BookingExpired);
                throw new ContractOperationException(ErrorCodes.BookingExpired);
            }

            await LockClassroomAsync(context, entity.ClassroomId, CancellationToken.None);

            var classroom = await _classroomService.GetClassroomAsync(entity.ClassroomId, CancellationToken.None);

            if (classroom is null)
            {
                LogBookingRejection("ApproveBooking", entity.Id, request.AdminId, ErrorCodes.ClassroomNotFound);
                throw new ContractOperationException(ErrorCodes.ClassroomNotFound);
            }

            if (classroom.Status != ClassroomStatuses.Available)
            {
                LogBookingRejection("ApproveBooking", entity.Id, request.AdminId, ErrorCodes.ClassroomUnavailable);
                throw new ContractOperationException(ErrorCodes.ClassroomUnavailable);
            }

            var reserveRequest = new ReserveSlotRequest(
                entity.Id,
                entity.ClassroomId,
                entity.StartTime,
                entity.EndTime);

            if (!BookingTransitions.IsAllowed(entity.Status, BookingStatuses.Approved))
            {
                LogBookingRejection("ApproveBooking", entity.Id, request.AdminId, ErrorCodes.InvalidBookingStatus);
                throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
            }

            await _reservationService.ReserveSlotAsync(
                reserveRequest,
                transaction.GetDbTransaction(),
                CancellationToken.None);

            await UpdateStatusConditionalAsync(
                context,
                entity.Id,
                BookingStatuses.Pending,
                BookingStatuses.Approved,
                entity.Version,
                CancellationToken.None);

            await transaction.CommitAsync(CancellationToken.None);

            entity.Status = BookingStatuses.Approved;

            _logger.LogInformation(
                "Booking approved: {Operation} {Result} BookingId={BookingId} AdminId={AdminId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
                "ApproveBooking",
                "Success",
                entity.Id,
                request.AdminId,
                entity.ClassroomId,
                entity.StartTime,
                entity.EndTime);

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
                "Booking operation conflict: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                "ApproveBooking",
                "Rejected",
                request.BookingId,
                ErrorCodes.ConcurrencyConflict);
            throw new ContractOperationException(ErrorCodes.ConcurrencyConflict);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Booking approve failed: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                "ApproveBooking",
                "Failed",
                request.BookingId,
                ErrorCodes.InternalError);

            throw new ContractOperationException(ErrorCodes.InternalError);
        }
    }

    public async Task<BookingDto> RejectBookingAsync(
        RejectBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await EnsureAdminAsync(request.AdminId, "RejectBooking", cancellationToken);

        await using var connection = await OpenSharedConnectionAsync();
        await using var context = BookingsDbContext.CreateForConnection(connection);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            CancellationToken.None);

        try
        {
            await LockBookingAsync(context, request.BookingId, CancellationToken.None);

            var entity = await FindRequiredAsync(
                context,
                request.BookingId,
                "RejectBooking",
                request.AdminId,
                CancellationToken.None);

            if (!BookingTransitions.IsAllowed(entity.Status, BookingStatuses.Rejected))
            {
                LogBookingRejection("RejectBooking", entity.Id, request.AdminId, ErrorCodes.InvalidBookingStatus);
                throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
            }

            await UpdateStatusConditionalAsync(
                context,
                entity.Id,
                BookingStatuses.Pending,
                BookingStatuses.Rejected,
                entity.Version,
                CancellationToken.None);

            await transaction.CommitAsync(CancellationToken.None);

            entity.Status = BookingStatuses.Rejected;
            entity.Version++;

            _logger.LogInformation(
                "Booking rejected: {Operation} {Result} BookingId={BookingId} AdminId={AdminId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
                "RejectBooking",
                "Success",
                entity.Id,
                request.AdminId,
                entity.ClassroomId,
                entity.StartTime,
                entity.EndTime);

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
        catch (Exception exception) when (IsSerializationFailure(exception))
        {
            _logger.LogWarning(
                "Booking operation conflict: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                "RejectBooking", "Rejected", request.BookingId, ErrorCodes.ConcurrencyConflict);
            throw new ContractOperationException(ErrorCodes.ConcurrencyConflict);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Booking reject failed: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                "RejectBooking",
                "Failed",
                request.BookingId,
                ErrorCodes.InternalError);

            throw new ContractOperationException(ErrorCodes.InternalError);
        }
    }

    public async Task<BookingDto> CancelBookingAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var connection = await OpenSharedConnectionAsync();
        await using var context = BookingsDbContext.CreateForConnection(connection);
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            CancellationToken.None);

        try
        {
            var entity = await FindRequiredAsync(
                context,
                bookingId,
                "CancelBooking",
                userId,
                CancellationToken.None);

            if (!isAdmin && entity.UserId != userId)
            {
                LogBookingRejection("CancelBooking", bookingId, userId, ErrorCodes.Forbidden);
                throw new ContractOperationException(ErrorCodes.Forbidden);
            }

            if (entity.Status == BookingStatuses.Cancelled)
            {
                return entity.ToDto();
            }

            if (entity.Status == BookingStatuses.Rejected)
            {
                LogBookingRejection("CancelBooking", bookingId, userId, ErrorCodes.InvalidBookingStatus);
                throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
            }

            if (entity.Status == BookingStatuses.Approved && !isAdmin)
            {
                LogBookingRejection("CancelBooking", bookingId, userId, ErrorCodes.InvalidBookingStatus);
                throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
            }

            if (!BookingTransitions.IsAllowed(entity.Status, BookingStatuses.Cancelled))
            {
                LogBookingRejection("CancelBooking", bookingId, userId, ErrorCodes.InvalidBookingStatus);
                throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
            }

            if (entity.Status == BookingStatuses.Approved)
            {
                var releaseResult = await _releaseService.ReleaseSlotAsync(
                    new ReleaseSlotRequest(
                        entity.Id,
                        entity.ClassroomId,
                        entity.StartTime,
                        entity.EndTime),
                    transaction.GetDbTransaction(),
                    CancellationToken.None);

                if (!releaseResult.Success)
                {
                    var errorCode = releaseResult.ErrorCode ?? ErrorCodes.InternalError;

                    if (errorCode == ErrorCodes.SlotNotReserved)
                    {
                        _logger.LogError(
                            "Booking cancel reconciliation: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                            "CancelBooking",
                            "Recovered",
                            bookingId,
                            errorCode);
                    }
                    else
                    {
                        LogBookingRejection("CancelBooking", bookingId, userId, errorCode);
                        throw new ContractOperationException(errorCode);
                    }
                }
            }

            await UpdateStatusConditionalAsync(
                context,
                entity.Id,
                entity.Status,
                BookingStatuses.Cancelled,
                entity.Version,
                CancellationToken.None);

            await transaction.CommitAsync(CancellationToken.None);

            entity.Status = BookingStatuses.Cancelled;

            _logger.LogInformation(
                "Booking cancelled: {Operation} {Result} BookingId={BookingId} UserId={UserId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
                "CancelBooking",
                "Success",
                entity.Id,
                userId,
                entity.ClassroomId,
                entity.StartTime,
                entity.EndTime);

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
        catch (Exception exception) when (IsSerializationFailure(exception))
        {
            _logger.LogWarning(
                "Booking operation conflict: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                "CancelBooking", "Rejected", bookingId, ErrorCodes.ConcurrencyConflict);
            throw new ContractOperationException(ErrorCodes.ConcurrencyConflict);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Booking cancel failed: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                "CancelBooking",
                "Failed",
                bookingId,
                ErrorCodes.InternalError);

            throw new ContractOperationException(ErrorCodes.InternalError);
        }
    }

    public async Task<BookingDto> GetBookingAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await FindRequiredAsync(context, bookingId, "GetBooking", Guid.Empty, cancellationToken);
        return entity.ToDto();
    }

    public async Task<IReadOnlyList<BookingDto>> GetUserBookingsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var items = await context.Bookings
            .AsNoTracking()
            .Where(booking => booking.UserId == userId)
            .OrderByDescending(booking => booking.StartTime)
            .ToListAsync(cancellationToken);

        _logger.LogInformation(
            "Booking history read: {Operation} {Result} UserId={UserId} BookingCount={BookingCount}",
            "GetUserBookings",
            "Success",
            userId,
            items.Count);

        return items.Select(booking => booking.ToDto()).ToList();
    }

    public async Task<IReadOnlyList<BookingDto>> GetAllBookingsAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var items = await context.Bookings
            .AsNoTracking()
            .OrderBy(booking => booking.StartTime)
            .ToListAsync(cancellationToken);

        _logger.LogInformation(
            "Booking list read: {Operation} {Result} BookingCount={BookingCount}",
            "GetAllBookings",
            "Success",
            items.Count);

        return items.Select(booking => booking.ToDto()).ToList();
    }

    private async Task<BookingEntity> FindRequiredAsync(
        BookingsDbContext context,
        Guid bookingId,
        string operation,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var entity = await context.Bookings
            .FirstOrDefaultAsync(booking => booking.Id == bookingId, cancellationToken);

        if (entity is not null)
        {
            return entity;
        }

        LogBookingRejection(operation, bookingId, actorId, ErrorCodes.BookingNotFound);
        throw new ContractOperationException(ErrorCodes.BookingNotFound);
    }

    private void LogCreateRejection(CreateBookingRequest request, string errorCode)
    {
        _logger.LogWarning(
            "Booking operation rejected: {Operation} {Result} UserId={UserId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime} ErrorCode={ErrorCode}",
            "CreateBooking",
            "Rejected",
            request.UserId,
            request.ClassroomId,
            request.StartTime,
            request.EndTime,
            errorCode);
    }

    private void LogBookingRejection(string operation, Guid bookingId, Guid actorId, string errorCode)
    {
        _logger.LogWarning(
            "Booking operation rejected: {Operation} {Result} BookingId={BookingId} UserId={UserId} ErrorCode={ErrorCode}",
            operation,
            "Rejected",
            bookingId,
            actorId,
            errorCode);
    }

    private async Task EnsureAdminAsync(Guid adminId, string operation, CancellationToken cancellationToken)
    {
        if (adminId == Guid.Empty)
        {
            LogBookingRejection(operation, Guid.Empty, adminId, ErrorCodes.InvalidRequest);
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }

        var admin = await _userService.GetUserAsync(adminId, cancellationToken);
        if (admin is null)
        {
            LogBookingRejection(operation, Guid.Empty, adminId, ErrorCodes.UserNotFound);
            throw new ContractOperationException(ErrorCodes.UserNotFound);
        }

        if (admin.Role != UserRoles.Admin)
        {
            LogBookingRejection(operation, Guid.Empty, adminId, ErrorCodes.Forbidden);
            throw new ContractOperationException(ErrorCodes.Forbidden);
        }
    }

    private static void ValidateRequest(CreateBookingRequest request)
    {
        if (request.UserId == Guid.Empty ||
            request.ClassroomId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.Purpose) ||
            request.Purpose.Trim().Length > 256)
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }
    }

    private async Task<DbConnection> OpenSharedConnectionAsync()
    {
        if (_connectionString is null)
        {
            await using var context = await _contextFactory.CreateDbContextAsync();
            _connectionString = context.Database.GetConnectionString()
                ?? throw new ContractOperationException(ErrorCodes.InternalError);
        }

        var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken.None);
        return connection;
    }

    private static Task LockBookingAsync(
        BookingsDbContext context,
        Guid bookingId,
        CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT 1 FROM \"Bookings\" WHERE \"Id\" = {bookingId} FOR UPDATE;",
        cancellationToken);

    private static Task LockClassroomAsync(
        BookingsDbContext context,
        Guid classroomId,
        CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT 1 FROM \"Classrooms\" WHERE \"Id\" = {classroomId} FOR UPDATE;",
        cancellationToken);

    private static bool IsSerializationFailure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: "40001" or "40P01" })
            {
                return true;
            }
        }

        return false;
    }

    private static async Task UpdateStatusConditionalAsync(
        BookingsDbContext context,
        Guid bookingId,
        string expectedStatus,
        string newStatus,
        int expectedVersion,
        CancellationToken cancellationToken)
    {
        var rows = await context.Bookings
            .Where(entity => entity.Id == bookingId
                && entity.Status == expectedStatus
                && entity.Version == expectedVersion)
            .ExecuteUpdateAsync(
                setter => setter
                    .SetProperty(x => x.Status, newStatus)
                    .SetProperty(x => x.Version, x => x.Version + 1),
                cancellationToken);
        if (rows == 0)
        {
            throw new ContractOperationException(ErrorCodes.ConcurrencyConflict);
        }
    }
}
