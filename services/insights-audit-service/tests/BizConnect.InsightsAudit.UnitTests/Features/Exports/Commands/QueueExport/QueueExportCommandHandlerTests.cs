using BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Commands.QueueExport;

public sealed class QueueExportCommandHandlerTests
{
    private readonly FakeExportStore _exports = new();
    private readonly FakeReportStore _reports = new();

    private Task<ExportStatus> Queue(QueueExportCommand command) => new QueueExportCommandHandler(new TestActor(), _exports, _reports).Handle(command, default);
    private static QueueExportCommand Report(string format = "XLSX") => new(TestData.Tenant, new ExportInput("MEMBERSHIP", format, TestData.Month), null, null);

    [Fact]
    public async Task QueuesReportExport() => Assert.Equal(ExportJobStatus.QUEUED, (await Queue(Report())).Status);

    [Fact]
    public async Task EmptyReportIsNotExported()
    {
        _reports.HasData = false;

        await Expect.Failure(() => Queue(Report()), 409, "REPORT_DATA_UNAVAILABLE");
        Assert.Equal(0, _exports.Queued);
    }

    [Fact]
    public async Task QueuesAuditExport() =>
        Assert.Equal("AUDIT", (await Queue(new QueueExportCommand(TestData.Tenant, null, TestData.AuditMonth, null))).Kind);
}
