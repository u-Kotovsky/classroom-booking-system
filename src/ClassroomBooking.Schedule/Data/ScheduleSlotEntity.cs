using ClassroomBooking.Contracts;

namespace ClassroomBooking.Schedule.Data;

public sealed class ScheduleSlotEntity
{
    public Guid Id { get; set; }

    public Guid? BookingId { get; set; }

    public Guid ClassroomId { get; set; }

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public string Status { get; set; } = SlotStatuses.Free;

    public ScheduleSlotDto ToDto() => new(
        Id,
        ClassroomId,
        ContractTime.AsUtc(StartTime),
        ContractTime.AsUtc(EndTime),
        Status);
}
