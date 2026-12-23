using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Commands.QueueExport;

/// <summary>
/// An activity log export is queued only for a caller who may read that log. The per-account limit comes from the
/// export options.
/// </summary>
[Trait("Scope", "Core")]
public sealed class QueueExportCommandHandlerTests
{
    private readonly FakeExportStore _exports = new();

    private Task<ExportStatus> Queue(QueueExportCommand command, TestActor? actor = null) =>
        new QueueExportCommandHandler(actor ?? new TestActor(), _exports, new ExportOptions(MaxOutstandingPerAccount: 3)).Handle(command, default);

    private static QueueExportCommand Log(Guid? correlation = null) => new(TestData.Tenant, TestData.AuditMonth, correlation);

    [Trait("Type", "N")]
    [Fact]
    public async Task QueuesTheActivityLogForTheCallerWithinTheAccountLimit()
    {
        var actor = new TestActor();
        var correlation = Guid.NewGuid();

        var job = await Queue(Log(correlation), actor);

        Assert.Equal((ExportJobStatus.QUEUED, "AUDIT"), (job.Status, job.Kind));
        var queued = Assert.Single(_exports.Queued);
        Assert.Equal(((Guid?)TestData.Tenant, actor.AccountId!.Value, (Guid?)correlation, 3), (queued.Tenant, queued.Actor, queued.Correlation, queued.Capacity));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CallerWithoutActivityLogReadIsRefused()
    {
        await Expect.Failure(() => Queue(Log(), new TestActor().Only("INSIGHTS_EXPORT", "INSIGHTS_REPORT_READ")), 403, "FORBIDDEN");

        Assert.Empty(_exports.Queued);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task SuperAdminQueuesThePlatformWideActivityLog()
    {
        var job = await Queue(new QueueExportCommand(null, TestData.AuditMonth, null), TestActor.SuperAdmin());

        Assert.Equal("AUDIT", job.Kind);
        var queued = Assert.Single(_exports.Queued);
        Assert.Equal(((Guid?)null, TestData.AuditMonth), (queued.Tenant, queued.Audit));
    }
}
