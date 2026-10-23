using BizConnect.Time;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class VietnamCalendarTests
{
    [Theory]
    [InlineData("2026-10-31T16:59:59Z", "2026-09-30T17:00:00Z", "2026-10-31T17:00:00Z")]
    [InlineData("2026-10-31T17:00:00Z", "2026-10-31T17:00:00Z", "2026-11-30T17:00:00Z")]
    public void MonthlyQuotaChangesAtVietnamMidnight(string instant, string expectedStart, string expectedEnd)
    {
        var period = VietnamTime.Month(DateTimeOffset.Parse(instant));
        Assert.Equal(DateTimeOffset.Parse(expectedStart), period.Start);
        Assert.Equal(DateTimeOffset.Parse(expectedEnd), period.End);
        Assert.Equal(TimeSpan.Zero, period.Start.Offset);
        Assert.True(VietnamTime.IsDayStart(period.Start));
    }

    [Fact]
    public void CalendarMonthEndsPreserveVietnamDateInsteadOfUtcCalendarDate()
    {
        // 01/02 00:30 Vietnam is still 31/01 UTC. One local month ends 01/03, not 28/02.
        var start = DateTimeOffset.Parse("2026-01-31T17:30:00Z");
        Assert.Equal(DateTimeOffset.Parse("2026-02-28T17:30:00Z"), VietnamTime.AddMonths(start, 1));
        Assert.Equal(DateTimeOffset.Parse("2026-01-31T17:00:00Z"), VietnamTime.DayStart(start));
    }
}
