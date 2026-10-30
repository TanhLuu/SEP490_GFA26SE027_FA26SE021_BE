using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

// Bổ sung Report 5: nâng độ phủ nhánh ≥80% cho quyền xem báo cáo, bộ lọc kỳ/phân trang và chuẩn hóa IP nhật ký.
public class ReportingEdgeCaseTests
{
    private sealed class Actor : ICurrentActor
    {
        public Guid? AccountId { get; init; } = Guid.NewGuid();
        public Guid? TenantId { get; init; }
        public string? Role { get; init; } = "ASSOCIATION_ADMIN";
        public IReadOnlySet<string> Permissions { get; init; } = new HashSet<string> { "INSIGHTS_REPORT_READ" };
    }

    [Fact(DisplayName = "FN-061-01-TC06: Quyền xem báo cáo theo vai trò, tenant và permission")]
    public void FN061_01_TC06_ReportingService_RequireAuthorization_Matrix()
    {
        var t1 = Guid.NewGuid();
        InsightsFailure Fail(Actor a, Guid? tenant) =>
            Assert.Throws<InsightsFailure>(() => ReportingService.RequireAuthorization(a, tenant, "INSIGHTS_REPORT_READ"));

        Assert.Equal(401, Fail(new Actor { AccountId = null, TenantId = t1 }, t1).Status);
        Assert.Equal(403, Fail(new Actor { TenantId = t1, Role = "BUSINESS_OWNER" }, t1).Status);
        Assert.Equal(403, Fail(new Actor { TenantId = t1 }, null).Status);
        Assert.Equal(403, Fail(new Actor { TenantId = t1 }, Guid.Empty).Status);
        Assert.Equal(403, Fail(new Actor { TenantId = t1, Role = "CUSTOM", Permissions = new HashSet<string>() }, t1).Status);

        var sa = new Actor { Role = "SUPER_ADMIN" };
        Assert.Equal(sa.AccountId, ReportingService.RequireAuthorization(sa, null, "INSIGHTS_REPORT_READ"));
        var custom = new Actor { TenantId = t1, Role = "CUSTOM" };
        Assert.Equal(custom.AccountId, ReportingService.RequireAuthorization(custom, t1, "INSIGHTS_REPORT_READ"));
    }

    [Fact(DisplayName = "FN-061-01-TC07: Kỳ báo cáo đúng 366 ngày, quá 366 ngày hoặc không phải UTC")]
    public void FN061_01_TC07_ReportingRules_Period_Boundaries()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        ReportingRules.Period(start, start.AddDays(366));
        Assert.Throws<InsightsFailure>(() => ReportingRules.Period(start, start.AddDays(366).AddSeconds(1)));
        Assert.Throws<InsightsFailure>(() => ReportingRules.Period(start.ToOffset(TimeSpan.FromHours(7)), start.AddDays(1)));
        Assert.Throws<InsightsFailure>(() => ReportingRules.Period(start, start));
        ReportingRules.Page(10000, 1);
        Assert.Throws<InsightsFailure>(() => ReportingRules.Page(10001, 20));
    }

    [Fact(DisplayName = "FN-062-01-TC04: Chuẩn hóa IP trống, IPv4, IPv6 và IPv4 ánh xạ IPv6")]
    public void FN062_01_TC04_ReportingRules_NormalizeIpAddress_Variants()
    {
        Assert.Null(ReportingRules.NormalizeIpAddress(null));
        Assert.Null(ReportingRules.NormalizeIpAddress(""));
        Assert.Equal("203.113.1.10", ReportingRules.NormalizeIpAddress("203.113.1.10"));
        Assert.Equal("203.113.1.10", ReportingRules.NormalizeIpAddress("::ffff:203.113.1.10"));
        Assert.Equal("2001:db8::1", ReportingRules.NormalizeIpAddress("2001:0db8:0000:0000:0000:0000:0000:0001"));
        Assert.Throws<InsightsFailure>(() => ReportingRules.NormalizeIpAddress(new string('1', 46)));
    }
}
