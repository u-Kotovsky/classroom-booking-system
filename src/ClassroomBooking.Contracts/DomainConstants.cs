namespace ClassroomBooking.Contracts;

public static class BookingStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
}

public static class ClassroomStatuses
{
    public const string Available = "Available";
    public const string Maintenance = "Maintenance";
    public const string Unavailable = "Unavailable";

    public static bool IsValid(string status) =>
        status is Available or Maintenance or Unavailable;
}

public static class SlotStatuses
{
    public const string Free = "Free";
    public const string Pending = "Pending";
    public const string Booked = "Booked";
    public const string Blocked = "Blocked";
}

public static class UserRoles
{
    public const string Student = "Student";
    public const string Teacher = "Teacher";
    public const string Admin = "Admin";

    public static bool IsValid(string role) => role is Student or Teacher or Admin;
}

public static class ErrorCodes
{
    public const string InvalidTimeInterval = "INVALID_TIME_INTERVAL";
    public const string ScheduleConflict = "SCHEDULE_CONFLICT";
    public const string SlotAlreadyReserved = "SLOT_ALREADY_RESERVED";
    public const string SlotNotReserved = "SLOT_NOT_RESERVED";
    public const string BookingNotFound = "BOOKING_NOT_FOUND";
    public const string BookingExpired = "BOOKING_EXPIRED";
    public const string InvalidBookingStatus = "INVALID_BOOKING_STATUS";
    public const string ClassroomNotFound = "CLASSROOM_NOT_FOUND";
    public const string ClassroomUnavailable = "CLASSROOM_UNAVAILABLE";
    public const string ClassroomAlreadyExists = "CLASSROOM_ALREADY_EXISTS";
    public const string InvalidClassroomStatus = "INVALID_CLASSROOM_STATUS";
    public const string Forbidden = "FORBIDDEN";
    public const string UserNotFound = "USER_NOT_FOUND";
    public const string InvalidUserRole = "INVALID_USER_ROLE";
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string InternalError = "INTERNAL_ERROR";
    public const string StorageBusy = "STORAGE_BUSY";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
