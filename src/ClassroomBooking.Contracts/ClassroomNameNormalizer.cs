namespace ClassroomBooking.Contracts;

public static class ClassroomNameNormalizer
{
    public static string Normalize(string value) =>
        string.Join(' ', (value ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static string ToKey(string value) => Normalize(value).ToUpperInvariant();
}
