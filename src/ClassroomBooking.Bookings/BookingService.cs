using ClassroomBooking.Bookings.Data;
using ClassroomBooking.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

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

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await FindRequiredAsync(context, request.BookingId, "ApproveBooking", request.AdminId, cancellationToken);

        if (entity.Status != BookingStatuses.Pending)
        {
            LogBookingRejection("ApproveBooking", entity.Id, request.AdminId, ErrorCodes.InvalidBookingStatus);
            throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
        }

        var classroom = await _classroomService.GetClassroomAsync(entity.ClassroomId, cancellationToken);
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

        var reserveRequest = new ReserveSlotRequest(entity.Id, entity.ClassroomId, entity.StartTime, entity.EndTime);
        await _reservationService.ReserveSlotAsync(reserveRequest, cancellationToken);

        entity.Status = BookingStatuses.Approved;
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(
                exception,
                "Booking approve failed after reservation: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                "ApproveBooking", "Failed", entity.Id, ErrorCodes.InternalError);

            await CompensateAsync("ApproveBooking", entity.Id, async () =>
            {
                await _releaseService.ReleaseSlotAsync(
                    new ReleaseSlotRequest(entity.Id, entity.ClassroomId, entity.StartTime, entity.EndTime),
                    CancellationToken.None);
            });

            throw new ContractOperationException(ErrorCodes.InternalError);
        }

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

    public async Task<BookingDto> RejectBookingAsync(
        RejectBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await EnsureAdminAsync(request.AdminId, "RejectBooking", cancellationToken);

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await FindRequiredAsync(context, request.BookingId, "RejectBooking", request.AdminId, cancellationToken);

        if (entity.Status != BookingStatuses.Pending)
        {
            LogBookingRejection("RejectBooking", entity.Id, request.AdminId, ErrorCodes.InvalidBookingStatus);
            throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
        }

        entity.Status = BookingStatuses.Rejected;
        await context.SaveChangesAsync(cancellationToken);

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

    public async Task<BookingDto> CancelBookingAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await FindRequiredAsync(context, bookingId, "CancelBooking", userId, cancellationToken);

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

        var released = false;
        if (entity.Status == BookingStatuses.Approved)
        {
            var releaseResult = await _releaseService.ReleaseSlotAsync(
                new ReleaseSlotRequest(entity.Id, entity.ClassroomId, entity.StartTime, entity.EndTime),
                cancellationToken);

            if (!releaseResult.Success && releaseResult.ErrorCode != ErrorCodes.SlotNotReserved)
            {
                var errorCode = releaseResult.ErrorCode ?? ErrorCodes.SlotNotReserved;
                LogBookingRejection("CancelBooking", bookingId, userId, errorCode);
                throw new ContractOperationException(errorCode);
            }

            released = releaseResult.Success;
        }

        entity.Status = BookingStatuses.Cancelled;
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(
                exception,
                "Booking cancel failed after release: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                "CancelBooking", "Failed", entity.Id, ErrorCodes.InternalError);

            if (released)
            {
                await CompensateAsync("CancelBooking", entity.Id, async () =>
                {
                    await _reservationService.ReserveSlotAsync(
                        new ReserveSlotRequest(entity.Id, entity.ClassroomId, entity.StartTime, entity.EndTime),
                        CancellationToken.None);
                });
            }

            throw new ContractOperationException(ErrorCodes.InternalError);
        }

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

    private async Task CompensateAsync(string operation, Guid bookingId, Func<Task> compensation)
    {
        try
        {
            await compensation();
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Booking compensation failed: {Operation} {Result} BookingId={BookingId} ErrorCode={ErrorCode}",
                operation, "Failed", bookingId, ErrorCodes.InternalError);
        }
    }

    private static void ValidateRequest(CreateBookingRequest request)
    {
        // Допуск 5 минут: заявка «с текущего момента» не считается прошедшей.
        var earliestStart = DateTime.UtcNow.AddMinutes(-5);
        if (request.UserId == Guid.Empty ||
            request.ClassroomId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.Purpose) ||
            request.Purpose.Trim().Length > 256 ||
            request.StartTime < earliestStart)
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }
    }
}
