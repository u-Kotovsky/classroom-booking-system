namespace ClassroomBooking.Contracts;

/// <summary>
/// Единое правило времени: хранение и сравнение только в UTC.
/// Значение без смещения (Unspecified) трактуется как UTC — см. docs/contracts.md §15.6.
/// </summary>
public static class ContractTime
{
    public static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public static DateTime? ToUtc(DateTime? value) =>
        value is null ? null : ToUtc(value.Value);

    public static DateTime AsUtc(DateTime stored) => DateTime.SpecifyKind(stored, DateTimeKind.Utc);

    public static bool IsValidInterval(DateTime startTime, DateTime endTime) => endTime > startTime;
}
