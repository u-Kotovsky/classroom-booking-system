namespace ClassroomBooking.Contracts;

public record ClassroomFilter(
    string? Building = null,
    string? Type = null,
    int? MinCapacity = null,
    string? Status = null);

public record CreateClassroomRequest(string Name, string Building, int Capacity, string Type);

public record UpdateClassroomRequest(string Name, string Building, int Capacity, string Type);

public record UpdateClassroomStatusRequest(string Status);

public record CreateUserRequest(string FullName, string Email, string Role, string Password);

public record RejectBookingRequest(Guid BookingId, Guid AdminId);
