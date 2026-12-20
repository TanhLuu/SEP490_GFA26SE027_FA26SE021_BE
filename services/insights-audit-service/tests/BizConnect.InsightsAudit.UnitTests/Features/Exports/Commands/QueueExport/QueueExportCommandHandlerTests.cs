using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Commands.QueueExport;

/// <summary>
/// An export is queued for the caller only when it can be produced: one report family of an association with observed
/// data in XLSX, read with that family's permission, or an activity log the caller may read. The per-account limit
/// comes from the export options.
/// </summary>
[Trait("Scope", "Core")]
public sealed class QueueExportCommandHandlerTests
{
    private readonly FakeExportStore _exports = new();
    private readonly FakeReportStore _reports = new();

    private Task<ExportStatus> Queue(QueueExportCommand command, TestActor? actor = null) =>
        new QueueExportCommandHandler(actor ?? new TestActor(), _exports, _reports, new ExportOptions(MaxOutstandingPerAccount: 3)).Handle(command, default);

    private static QueueExportCommand Report(string code = "MEMBERSHIP", string format = "XLSX", Guid? correlation = null) =>
        new(TestData.Tenant, new ExportInput(code, format, TestData.Month), null, correlation);

    [Trait("Type", "N")]
    [Fact]
    public async Task QueuesTheReportForTheCallerWithinTheAccountLimit()
    {
        var actor = new TestActor();
        var correlation = Guid.NewGuid();

        var job = await Queue(Report(correlation: correlation), actor);

        Assert.Equal((ExportJobStatus.QUEUED, "MEMBERSHIP"), (job.Status, job.Kind));
        var queued = Assert.Single(_exports.Queued);
        Assert.Equal(((Guid?)TestData.Tenant, actor.AccountId!.Value, (Guid?)correlation, 3), (queued.Tenant, queued.Actor, queued.Correlation, queued.Capacity));
        Assert.Null(queued.Audit);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ReportWithoutObservedDataIsNotQueued()
    {
        _reports.HasData = false;

        await Expect.Failure(() => Queue(Report()), 409, "REPORT_DATA_UNAVAILABLE");

        Assert.Empty(_exports.Queued);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PaymentReportNeedsTheFinancialPermission()
    {
        await Expect.Failure(() => Queue(Report("PAYMENT")), 403, "FORBIDDEN");

        // Refused before the report data is read.
        Assert.Equal((0, 0), (_reports.Reads.Count, _exports.Queued.Count));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task SuperAdminQueuesThePlatformWideActivityLog()
    {
        var job = await Queue(new QueueExportCommand(null, null, TestData.AuditMonth, null), TestActor.SuperAdmin());

        Assert.Equal("AUDIT", job.Kind);
        var queued = Assert.Single(_exports.Queued);
        Assert.Equal(((Guid?)null, TestData.AuditMonth), (queued.Tenant, queued.Audit));
        Assert.Empty(_reports.Reads);
    }
}
