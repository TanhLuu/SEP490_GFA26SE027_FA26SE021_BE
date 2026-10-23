using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class VietnamReportQueryTests
{
    [Fact]
    public void DailyReportAnchorCanBeTranslatedByPostgresWithoutOpeningAConnection()
    {
        using var db = new InsightsAuditDbContext(new DbContextOptionsBuilder<InsightsAuditDbContext>()
            .UseNpgsql("Host=unused.invalid;Database=unused;Username=unused").Options);
        var start = DateTimeOffset.Parse("2026-10-31T17:00:00Z");
        var sql = db.MetricSnapshots.Where(row => row.PeriodStart >= start && row.PeriodStart.TimeOfDay == start.TimeOfDay).ToQueryString();
        Assert.Contains("period_start", sql);
        Assert.Contains("17:00:00", sql);
    }
}
