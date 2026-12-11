namespace ClassroomBooking.Api.Infrastructure;

public sealed class OrganizationTime
{
    private readonly TimeZoneInfo _timeZone;

    public OrganizationTime(string timeZoneId)
    {
        try
        {
            _timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            _timeZone = TimeZoneInfo.Utc;
        }
    }

    public string TimeZoneId => _timeZone.Id;
    public string DisplayName => _timeZone.DisplayName;

    public DateTime ToOrg(DateTime utc)
    {
        var kind = utc.Kind == DateTimeKind.Utc ? utc : DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(kind, _timeZone);
    }

    public DateTime ToUtc(DateTime orgLocal) => orgLocal.Kind switch
    {
        DateTimeKind.Utc => orgLocal,
        DateTimeKind.Local => orgLocal.ToUniversalTime(),
        _ => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(orgLocal, DateTimeKind.Unspecified), _timeZone)
    };

    public DateOnly ToOrgDate(DateTime utc) => DateOnly.FromDateTime(ToOrg(utc));

    public string Format(DateTime utc) => ToOrg(utc).ToString("dd.MM.yyyy HH:mm");
    public string FormatTime(DateTime utc) => ToOrg(utc).ToString("HH:mm");
}
