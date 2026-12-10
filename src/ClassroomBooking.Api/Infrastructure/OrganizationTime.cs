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

    public DateTime ToUtc(DateTime orgLocal)
    {
        var kind = orgLocal.Kind == DateTimeKind.Unspecified ? orgLocal : orgLocal.ToUniversalTime();
        if (orgLocal.Kind == DateTimeKind.Unspecified)
        {
            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(orgLocal, DateTimeKind.Unspecified), _timeZone);
        }
        return orgLocal.ToUniversalTime();
    }

    public string Format(DateTime utc) => ToOrg(utc).ToString("dd.MM.yyyy HH:mm");
    public string FormatForInput(DateTime utc) => ToOrg(utc).ToString("yyyy-MM-ddTHH:mm");
    public string FormatDate(DateTime utc) => ToOrg(utc).ToString("dd.MM.yyyy");
    public string FormatTime(DateTime utc) => ToOrg(utc).ToString("HH:mm");
}
