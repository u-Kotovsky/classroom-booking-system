using ClassroomBooking.Api.Infrastructure;
using Xunit;

namespace ClassroomBooking.UnitTests;

public class OrganizationTimeTests
{
    private static readonly OrganizationTime Moscow = new("Europe/Moscow");

    [Fact]
    public void ToUtc_WithUnspecifiedKind_UsesOrganizationTimeZone()
    {
        var local = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Unspecified);
        var utc = Moscow.ToUtc(local);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(new DateTime(2026, 12, 11, 9, 0, 0, DateTimeKind.Utc), utc);
    }

    [Fact]
    public void ToOrg_AndToUtc_Roundtrip()
    {
        var utc = new DateTime(2026, 12, 11, 9, 0, 0, DateTimeKind.Utc);
        var local = Moscow.ToOrg(utc);
        Assert.Equal(new DateTime(2026, 12, 11, 12, 0, 0), local);
        Assert.Equal(utc, Moscow.ToUtc(local));
    }

    [Fact]
    public void ToUtc_WithUtcKind_PreservesInstant()
    {
        var utc = new DateTime(2026, 12, 11, 9, 0, 0, DateTimeKind.Utc);
        Assert.Equal(utc, Moscow.ToUtc(utc));
    }

    [Fact]
    public void ToUtc_WithLocalKind_ConvertsInstant()
    {
        var utc = new DateTime(2026, 12, 11, 9, 0, 0, DateTimeKind.Utc);
        Assert.Equal(utc, Moscow.ToUtc(utc.ToLocalTime()));
    }

    [Fact]
    public void ToOrgDate_UsesOrganizationCalendarDate()
    {
        var utc = new DateTime(2026, 12, 11, 22, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 12, 12), Moscow.ToOrgDate(utc));
    }

    [Fact]
    public void Constructor_WithUnknownTimeZone_FallsBackToUtc()
    {
        var time = new OrganizationTime("Invalid/TimeZone");
        var value = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Unspecified);
        var utc = time.ToUtc(value);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(value.Ticks, utc.Ticks);
    }
}
