using BizConnect.InsightsAudit.Application.Behaviors;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit.Queries.SearchAudit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExport;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Behaviors;

public sealed class InsightsPackageBehaviorTests
{
    // FN-059-02 Request and download report export
    [Fact, UnitCase("FN-059-02", "UTCID08", "A", Pre = "Association package has no report export", Input = "export status request",
        Return = "Blocked before the handler runs", Exception = "InsightsFailure 403 PACKAGE_CAPABILITY_DISABLED")]
    public async Task FN059_02_UTCID08_ExportBlockedWithoutPackage()
    {
        var behavior = new InsightsPackageBehavior<GetExportQuery, ExportStatus>(new TestActor(), new FakePackagePolicy { Disabled = "REPORT_EXPORT" });
        var ran = false;

        await Expect.Failure(() => behavior.Handle(new GetExportQuery(TestData.Tenant, Guid.NewGuid(), false), _ => { ran = true; return Task.FromResult<ExportStatus>(null!); }, default),
            403, "PACKAGE_CAPABILITY_DISABLED");
        Assert.False(ran);
    }

    // FN-060-01 Search activity log
    [Fact, UnitCase("FN-060-01", "UTCID04", "N", Pre = "Super Admin", Input = "platform-wide audit search (no association)",
        Return = "Passed to the handler without a package check")]
    public async Task FN060_01_UTCID04_PlatformWideRequestSkipsPackageCheck()
    {
        var policy = new FakePackagePolicy();
        var behavior = new InsightsPackageBehavior<SearchAuditQuery, PageResult<AuditEvent>>(TestActor.SuperAdmin(), policy);
        var ran = false;

        await behavior.Handle(new SearchAuditQuery(null, TestData.AuditMonth, null), _ => { ran = true; return Task.FromResult<PageResult<AuditEvent>>(null!); }, default);

        Assert.True(ran);
        Assert.Empty(policy.Checked);
    }
}
