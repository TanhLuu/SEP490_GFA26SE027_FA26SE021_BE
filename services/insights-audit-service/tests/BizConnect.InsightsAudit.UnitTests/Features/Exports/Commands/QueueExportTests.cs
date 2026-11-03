using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Commands.QueueExport;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Commands;

public sealed class QueueExportTests
{
    private readonly FakeExportStore _exports = new();
    private readonly FakeReportStore _reports = new();

    private Task<ExportStatus> Queue(QueueExportCommand command) => new QueueExportCommandHandler(new TestActor(), _exports, _reports).Handle(command, default);
    private static QueueExportCommand Report(string format = "CSV") => new(TestData.Tenant, new ExportInput("MEMBERSHIP", format, TestData.Month), null, null);

    // FN-059-02 Request and download report export
    [Fact, UnitCase("FN-059-02", "UTCID01", "N", Pre = "Report has data for the period", Input = "MEMBERSHIP report as CSV", Return = "Export job QUEUED")]
    public async Task FN059_02_UTCID01_QueuesReportExport() => Assert.Equal(ExportJobStatus.QUEUED, (await Queue(Report())).Status);

    [Fact, UnitCase("FN-059-02", "UTCID02", "A", Pre = "No data recorded for the period", Input = "MEMBERSHIP report as CSV", Return = "Nothing queued",
        Exception = "InsightsFailure 409 REPORT_DATA_UNAVAILABLE")]
    public async Task FN059_02_UTCID02_EmptyReportIsNotExported()
    {
        _reports.HasData = false;

        await Expect.Failure(() => Queue(Report()), 409, "REPORT_DATA_UNAVAILABLE");
        Assert.Equal(0, _exports.Queued);
    }

    [Fact, UnitCase("FN-059-02", "UTCID03", "A", Pre = "None", Input = "format DOCX", Return = "Rejected", Exception = "InsightsFailure 400 FORMAT_NOT_SUPPORTED")]
    public Task FN059_02_UTCID03_UnsupportedFormatIsRejected() => Expect.Failure(() => Queue(Report("DOCX")), 400, "FORMAT_NOT_SUPPORTED");

    // FN-060-02 Request and download activity log export
    [Fact, UnitCase("FN-060-02", "UTCID01", "N", Pre = "Admin with audit permission", Input = "activity log export for 30 days", Return = "Export job QUEUED")]
    public async Task FN060_02_UTCID01_QueuesAuditExport() =>
        Assert.Equal("AUDIT", (await Queue(new QueueExportCommand(TestData.Tenant, null, TestData.AuditMonth, null))).Kind);
}
