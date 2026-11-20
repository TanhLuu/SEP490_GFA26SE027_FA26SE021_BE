using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Queries.DownloadExport;

public sealed class DownloadExportQueryHandlerTests
{
    private readonly FakeExportStore _exports = new();

    private Task<ExportDownload> Download(Guid id, bool audit = false, TestActor? actor = null) =>
        new DownloadExportQueryHandler(actor ?? new TestActor(), _exports).Handle(new(TestData.Tenant, id, audit), default);

    [Fact]
    public async Task DownloadsReadyReport()
    {
        var file = await Download(_exports.Add("MEMBERSHIP").Id);

        Assert.Equal("report.xlsx", file.FileName);
    }

    [Fact]
    public async Task ActivityLogNeedsAuditPermission()
    {
        var job = _exports.Add("AUDIT");

        await Download(job.Id, audit: true);
        await Expect.Failure(() => Download(job.Id, audit: true, new TestActor { Permissions = new HashSet<string> { "INSIGHTS_EXPORT" } }), 403, "FORBIDDEN");
    }

    [Fact]
    public Task PaymentReportNeedsFinancialPermission() => Expect.Failure(() => Download(_exports.Add("PAYMENT").Id), 403, "FORBIDDEN");

    [Fact]
    public Task UnknownExportIsNotFound() => Expect.Failure(() => Download(Guid.NewGuid()), 404, "EXPORT_NOT_FOUND");

    [Fact]
    public Task RetiredReportIsGone() => Expect.Failure(() => Download(_exports.Add("COMMUNICATION").Id), 410, "REPORT_NOT_SUPPORTED");
}
