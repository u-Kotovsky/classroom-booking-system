namespace ClassroomBooking.Contracts;

public record ClassroomFilter(
    string? Building = null,
    string? Type = null,
    int? MinCapacity = null,
    string? Status = null,
    string? Equipment = null,
    DateTime? StartTime = null,
    DateTime? EndTime = null);

public record CreateClassroomRequest(
    string Name,
    string Building,
    int Capacity,
    string Type,
    string? Equipment = null);

public record UpdateClassroomRequest(
    string Name,
    string Building,
    int Capacity,
    string Type,
    string? Equipment = null);

public record UpdateClassroomStatusRequest(string Status);

public record CreateUserRequest(
    string FullName,
    string Email,
    string Role,
    string Password);

public record RejectBookingRequest(
    Guid BookingId,
    Guid AdminId);

public record BlockSlotRequest(
    Guid ClassroomId,
    DateTime StartTime,
    DateTime EndTime);

public record UnblockSlotRequest(Guid SlotId);
