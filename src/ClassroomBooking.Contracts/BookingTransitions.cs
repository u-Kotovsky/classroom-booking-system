namespace ClassroomBooking.Contracts;

public static class BookingTransitions
{
    public static bool IsAllowed(string from, string to) =>
        (from, to) switch
        {
            (BookingStatuses.Pending, BookingStatuses.Approved) => true,
            (BookingStatuses.Pending, BookingStatuses.Rejected) => true,
            (BookingStatuses.Pending, BookingStatuses.Cancelled) => true,
            (BookingStatuses.Approved, BookingStatuses.Cancelled) => true,
            _ => false
        };
}
