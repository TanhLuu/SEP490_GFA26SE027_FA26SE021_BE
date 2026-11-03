using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.Audit.Queries.SearchAudit;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;
using BizConnect.InsightsAudit.Application.Features.Reports.Queries.GetReport;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

/// <summary>Additional FN-058-01, FN-059 and FN-060 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class InsightsTests
{
    private EngagementRiskProjection Projection(string? context, Guid? membership = null)
        => new() { TenantId = _tenant, CompanyId = Guid.NewGuid(), MembershipId = membership ?? Guid.NewGuid(), ContextJson = context };

    // FN-058-01
    [Fact, UnitCase("FN-058-01", "UTCID07", "A", Pre = "Member projection without context", Input = "build dashboard row",
        Return = "CompanyName null; no industries")]
    public void FN058_01_UTCID07_NoContext()
    {
        var row = EngagementDashboard.Row(Projection(null));
        Assert.Null(row.CompanyName);
        Assert.Empty(row.Industries);
    }

    [Fact, UnitCase("FN-058-01", "UTCID08", "A", Pre = "Context JSON is malformed", Input = "Context('{not json')",
        Return = "null (context ignored)")]
    public void FN058_01_UTCID08_MalformedContext() => Assert.Null(EngagementDashboard.Context("{not json"));

    [Fact, UnitCase("FN-058-01", "UTCID09", "B", Pre = "Max 20 industries in context", Input = "context with 21 industries",
        Return = "null (context ignored)")]
    public void FN058_01_UTCID09_TooManyIndustries()
    {
        var industries = string.Join(",", Enumerable.Range(1, 21).Select(i => $"\"N{i}\""));
        Assert.Null(EngagementDashboard.Context($"{{\"companyName\":\"ABC Corp\",\"industries\":[{industries}]}}"));
    }

    [Fact, UnitCase("FN-058-01", "UTCID10", "A", Pre = "Context reports overdueInvoices = -1", Input = "Context(json)",
        Return = "null (negative counts rejected)")]
    public void FN058_01_UTCID10_NegativeCount()
        => Assert.Null(EngagementDashboard.Context("{\"companyName\":\"ABC Corp\",\"industries\":[],\"overdueInvoices\":-1}"));

    [Fact, UnitCase("FN-058-01", "UTCID11", "A", Pre = "Member projection without membership id", Input = "build dashboard row",
        Return = "CanExplain = false")]
    public void FN058_01_UTCID11_NoMembership() => Assert.False(EngagementDashboard.Row(Projection(null, Guid.Empty)).CanExplain);

    [Fact, UnitCase("FN-058-01", "UTCID12", "B", Pre = "Association admin of T1", Input = "page = 0",
        Return = "No data", Exception = "InsightsFailure 400 INVALID_FILTER")]
    public async Task FN058_01_UTCID12_PageZero()
        => Assert.Equal("INVALID_FILTER", (await Fails(() => Reports(Admin(Read)).Handle(new GetEngagementRisksQuery(_tenant, 0, 20), default))).Code);

    [Fact, UnitCase("FN-058-01", "UTCID13", "N", Pre = "Member directory not configured", Input = "page 1, size 20",
        Return = "Store called without a roster")]
    public async Task FN058_01_UTCID13_NoRosterSource()
    {
        await Reports(Admin(Read)).Handle(new GetEngagementRisksQuery(_tenant, 1, 20), default);
        Assert.Null(_store.Roster);
    }

    [Fact, UnitCase("FN-058-01", "UTCID14", "A", Pre = "Caller not signed in", Input = "open member care page of T1",
        Return = "No data", Exception = "InsightsFailure 401")]
    public async Task FN058_01_UTCID14_Unauthenticated()
        => Assert.Equal(401, (await Fails(() => Reports(new Actor { AccountId = null, TenantId = _tenant, Role = "ASSOCIATION_ADMIN", Permissions = new HashSet<string> { Read } })
            .Handle(new GetEngagementRisksQuery(_tenant, 1, 20), default))).Status);

    // FN-059-01
    [Fact, UnitCase("FN-059-01", "UTCID07", "B", Pre = "No observed data for October", Input = "report MEMBERSHIP",
        Return = "Availability NO_DATA; no rows")]
    public async Task FN059_01_UTCID07_NoData()
    {
        _store.ObservedData = false;
        var report = await Reports(Admin(Read)).Handle(new GetReportQuery(_tenant, "MEMBERSHIP", October), default);
        Assert.Equal("NO_DATA", report.Availability);
        Assert.Empty(report.Current);
    }

    // FN-059-02
    [Fact, UnitCase("FN-059-02", "UTCID07", "A", Pre = "Super admin with export permissions", Input = "export MEMBERSHIP report without tenant",
        Return = "No job", Exception = "InsightsFailure 400 TENANT_SCOPE_REQUIRED")]
    public async Task FN059_02_UTCID07_ReportNeedsTenant()
    {
        Assert.Equal("TENANT_SCOPE_REQUIRED", (await Fails(() => Reports(SuperAdmin(Read, Export)).Handle(new QueueExportCommand(null, new ExportInput("MEMBERSHIP", "CSV", October), null, null), default))).Code);
        Assert.Equal(0, _store.Queued);
    }

    // FN-060-01
    [Fact, UnitCase("FN-060-01", "UTCID07", "A", Pre = "Admin of T1 without INSIGHTS_AUDIT_READ", Input = "search log",
        Return = "No data", Exception = "InsightsFailure 403 FORBIDDEN")]
    public async Task FN060_01_UTCID07_NoAuditPermission()
        => Assert.Equal(403, (await Fails(() => Reports(Admin(Read)).Handle(new SearchAuditQuery(_tenant, Filter(), null), default))).Status);

    // FN-060-02
    [Fact, UnitCase("FN-060-02", "UTCID06", "A", Pre = "Audit export of T1 READY; caller is admin of T2", Input = "download it through T1",
        Return = "No file", Exception = "InsightsFailure 403 FORBIDDEN")]
    public async Task FN060_02_UTCID06_OtherTenantDownload()
    {
        var id = _store.Ready("AUDIT").Id;
        var other = new Actor { TenantId = Guid.NewGuid(), Role = "ASSOCIATION_ADMIN", Permissions = new HashSet<string> { Export, Audit } };
        Assert.Equal(403, (await Fails(() => Reports(other).Handle(new DownloadExportQuery(_tenant, id, true), default))).Status);
    }

    [Fact, UnitCase("FN-060-02", "UTCID07", "A", Pre = "Super admin with INSIGHTS_AUDIT_READ only", Input = "export platform-wide log",
        Return = "No job", Exception = "InsightsFailure 403 FORBIDDEN")]
    public async Task FN060_02_UTCID07_SuperAdminWithoutExport()
    {
        Assert.Equal(403, (await Fails(() => Reports(SuperAdmin(Audit)).Handle(new QueueExportCommand(null, null, Filter(), null), default))).Status);
        Assert.Equal(0, _store.Queued);
    }
}
