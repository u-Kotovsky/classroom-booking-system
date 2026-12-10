using ClassroomBooking.Contracts;

namespace ClassroomBooking.Bookings.Data;

public sealed class BookingEntity
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid ClassroomId { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public string Purpose { get; set; } = string.Empty;

    public string Status { get; set; } = BookingStatuses.Pending;

    public int Version { get; set; }

    public BookingDto ToDto() => new(
        Id,
        UserId,
        ClassroomId,
        ContractTime.AsUtc(StartTime),
        ContractTime.AsUtc(EndTime),
        Purpose,
        Status);
}
