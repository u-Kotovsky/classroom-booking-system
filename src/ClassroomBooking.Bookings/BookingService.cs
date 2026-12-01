using System.Collections.Concurrent;
using ClassroomBooking.Contracts;
using Microsoft.Extensions.Logging;

namespace ClassroomBooking.Bookings;

public sealed class BookingService : IBookingService
{
    private readonly ConcurrentDictionary<Guid, BookingDto> _bookings = new();
    private readonly IScheduleConflictService _conflictService;
    private readonly IScheduleReservationService _reservationService;
    private readonly IScheduleReleaseService _releaseService;
    private readonly IClassroomService _classroomService;
    private readonly IUserService _userService;
    private readonly ILogger<BookingService> _logger;

    public BookingService(
        IScheduleConflictService conflictService,
        IScheduleReservationService reservationService,
        IScheduleReleaseService releaseService,
        IClassroomService classroomService,
        IUserService userService,
        ILogger<BookingService> logger)
    {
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

        if (request.EndTime <= request.StartTime)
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

        var booking = new BookingDto(
            Guid.NewGuid(),
            request.UserId,
            request.ClassroomId,
            request.StartTime,
            request.EndTime,
            request.Purpose.Trim(),
            BookingStatuses.Pending);

        _bookings[booking.Id] = booking;

        _logger.LogInformation(
            "Booking created: {Operation} {Result} BookingId={BookingId} UserId={UserId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "CreateBooking",
            "Success",
            booking.Id,
            booking.UserId,
            booking.ClassroomId,
            booking.StartTime,
            booking.EndTime);

        return booking;
    }

    public async Task<BookingDto> ApproveBookingAsync(
        ApproveBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var booking = GetRequiredBooking(request.BookingId, "ApproveBooking", request.AdminId);

        if (booking.Status != BookingStatuses.Pending)
        {
            LogBookingRejection("ApproveBooking", booking.Id, request.AdminId, ErrorCodes.InvalidBookingStatus);
            throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
        }

        await _reservationService.ReserveSlotAsync(
            new ReserveSlotRequest(booking.Id, booking.ClassroomId, booking.StartTime, booking.EndTime),
            cancellationToken);

        var approved = booking with { Status = BookingStatuses.Approved };
        _bookings[approved.Id] = approved;

        _logger.LogInformation(
            "Booking approved: {Operation} {Result} BookingId={BookingId} AdminId={AdminId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "ApproveBooking",
            "Success",
            approved.Id,
            request.AdminId,
            approved.ClassroomId,
            approved.StartTime,
            approved.EndTime);

        return approved;
    }

    public Task<BookingDto> RejectBookingAsync(
        RejectBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var booking = GetRequiredBooking(request.BookingId, "RejectBooking", request.AdminId);

        if (booking.Status != BookingStatuses.Pending)
        {
            LogBookingRejection("RejectBooking", booking.Id, request.AdminId, ErrorCodes.InvalidBookingStatus);
            throw new ContractOperationException(ErrorCodes.InvalidBookingStatus);
        }

        var rejected = booking with { Status = BookingStatuses.Rejected };
        _bookings[rejected.Id] = rejected;

        _logger.LogInformation(
            "Booking rejected: {Operation} {Result} BookingId={BookingId} AdminId={AdminId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "RejectBooking",
            "Success",
            rejected.Id,
            request.AdminId,
            rejected.ClassroomId,
            rejected.StartTime,
            rejected.EndTime);

        return Task.FromResult(rejected);
    }

    public async Task<BookingDto> CancelBookingAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var booking = GetRequiredBooking(bookingId, "CancelBooking", userId);

        if (!isAdmin && booking.UserId != userId)
        {
            LogBookingRejection("CancelBooking", bookingId, userId, ErrorCodes.Forbidden);
            throw new ContractOperationException(ErrorCodes.Forbidden);
        }

        if (booking.Status == BookingStatuses.Cancelled)
        {
            return booking;
        }

        if (booking.Status == BookingStatuses.Approved)
        {
            var releaseResult = await _releaseService.ReleaseSlotAsync(
                new ReleaseSlotRequest(booking.Id, booking.ClassroomId, booking.StartTime, booking.EndTime),
                cancellationToken);

            if (!releaseResult.Success && releaseResult.ErrorCode != ErrorCodes.SlotNotReserved)
            {
                var errorCode = releaseResult.ErrorCode ?? ErrorCodes.SlotNotReserved;
                LogBookingRejection("CancelBooking", bookingId, userId, errorCode);
                throw new ContractOperationException(errorCode);
            }
        }

        var cancelled = booking with { Status = BookingStatuses.Cancelled };
        _bookings[cancelled.Id] = cancelled;

        _logger.LogInformation(
            "Booking cancelled: {Operation} {Result} BookingId={BookingId} UserId={UserId} ClassroomId={ClassroomId} StartTime={StartTime} EndTime={EndTime}",
            "CancelBooking",
            "Success",
            cancelled.Id,
            userId,
            cancelled.ClassroomId,
            cancelled.StartTime,
            cancelled.EndTime);

        return cancelled;
    }

    public Task<BookingDto> GetBookingAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(GetRequiredBooking(bookingId, "GetBooking", Guid.Empty));
    }

    public Task<IReadOnlyList<BookingDto>> GetUserBookingsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<BookingDto> result = _bookings.Values
            .Where(booking => booking.UserId == userId)
            .OrderByDescending(booking => booking.StartTime)
            .ToList();

        _logger.LogInformation(
            "Booking history read: {Operation} {Result} UserId={UserId} BookingCount={BookingCount}",
            "GetUserBookings",
            "Success",
            userId,
            result.Count);

        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<BookingDto>> GetAllBookingsAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<BookingDto> result = _bookings.Values
            .OrderBy(booking => booking.StartTime)
            .ToList();

        _logger.LogInformation(
            "Booking list read: {Operation} {Result} BookingCount={BookingCount}",
            "GetAllBookings",
            "Success",
            result.Count);

        return Task.FromResult(result);
    }

    private BookingDto GetRequiredBooking(Guid bookingId, string operation, Guid actorId)
    {
        if (_bookings.TryGetValue(bookingId, out var booking))
        {
            return booking;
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

    private static void ValidateRequest(CreateBookingRequest request)
    {
        // Допуск 5 минут: заявка «с текущего момента» не считается прошедшей.
        var earliestStart = DateTime.UtcNow.AddMinutes(-5);

        if (request.UserId == Guid.Empty ||
            request.ClassroomId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.Purpose) ||
            request.StartTime < earliestStart)
        {
            throw new ContractOperationException(ErrorCodes.InvalidRequest);
        }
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
}
