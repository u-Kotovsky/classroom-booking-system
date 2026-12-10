using System.Data.Common;

namespace ClassroomBooking.Contracts;

public interface IScheduleConflictService
{
    Task<CheckAvailabilityResult> CheckAvailabilityAsync(
        CheckAvailabilityRequest request,
        CancellationToken cancellationToken = default);
}

public interface IScheduleReservationService
{
    Task<ScheduleSlotDto> ReserveSlotAsync(
        ReserveSlotRequest request,
        DbTransaction? transaction = null,
        CancellationToken cancellationToken = default);
}

public interface IScheduleReleaseService
{
    Task<ReleaseSlotResult> ReleaseSlotAsync(
        ReleaseSlotRequest request,
        DbTransaction? transaction = null,
        CancellationToken cancellationToken = default);
}

public interface IBookingService
{
    Task<BookingDto> CreateBookingAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingDto> ApproveBookingAsync(
        ApproveBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingDto> RejectBookingAsync(
        RejectBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<BookingDto> CancelBookingAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<BookingDto> GetBookingAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookingDto>> GetUserBookingsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookingDto>> GetAllBookingsAsync(
        CancellationToken cancellationToken = default);
}
