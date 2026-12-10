namespace ClassroomBooking.Contracts;

public static class BookingRules
{
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(4);
    public static readonly TimeSpan MaxAdvance = TimeSpan.FromDays(30);

    public static bool IsExpired(DateTime endTime, DateTime now) => endTime <= now;
}
