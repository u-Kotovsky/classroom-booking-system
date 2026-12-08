using ClassroomBooking.Contracts;
using Xunit;

namespace ClassroomBooking.UnitTests;

public class ContractTimeTests
{
    [Fact]
    public void ToUtc_WithLocalKind_ConvertsInstant()
    {
        var utc = new DateTime(2026, 12, 4, 9, 0, 0, DateTimeKind.Utc);
        var local = utc.ToLocalTime();

        Assert.Equal(utc, ContractTime.ToUtc(local));
    }

    [Fact]
    public void ToUtc_WithUnspecifiedKind_TreatsValueAsUtc()
    {
        var value = new DateTime(2026, 12, 4, 9, 0, 0, DateTimeKind.Unspecified);
        var result = ContractTime.ToUtc(value);

        Assert.Equal(DateTimeKind.Utc, result.Kind);
        Assert.Equal(value.Ticks, result.Ticks);
    }

    [Fact]
    public void IsValidInterval_WithEqualBounds_ReturnsFalse()
    {
        var moment = DateTime.UtcNow;

        Assert.False(ContractTime.IsValidInterval(moment, moment));
    }
}
