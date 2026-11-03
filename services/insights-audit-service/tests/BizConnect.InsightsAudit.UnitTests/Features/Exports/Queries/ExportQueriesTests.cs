using BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExport;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Queries;

public sealed class ExportQueriesTests
{
    private readonly FakeExportStore _exports = new();

    // FN-059-02 Request and download report export
    [Fact, UnitCase("FN-059-02", "UTCID04", "N", Pre = "Ready MEMBERSHIP export", Input = "export id", Return = "Status READY")]
    public async Task FN059_02_UTCID04_ReturnsExportStatus()
    {
        var job = _exports.Add("MEMBERSHIP");

        var status = await new GetExportQueryHandler(new TestActor(), _exports).Handle(new GetExportQuery(TestData.Tenant, job.Id, false), default);

        Assert.Equal(ExportJobStatus.READY, status.Status);
    }

    [Fact, UnitCase("FN-059-02", "UTCID05", "A", Pre = "None", Input = "unknown export id", Return = "Not found", Exception = "InsightsFailure 404 EXPORT_NOT_FOUND")]
    public Task FN059_02_UTCID05_UnknownExportIsNotFound() => Expect.Failure(
        () => new GetExportQueryHandler(new TestActor(), _exports).Handle(new GetExportQuery(TestData.Tenant, Guid.NewGuid(), false), default), 404, "EXPORT_NOT_FOUND");

    [Fact, UnitCase("FN-059-02", "UTCID06", "N", Pre = "Ready MEMBERSHIP export", Input = "download", Return = "CSV file")]
    public async Task FN059_02_UTCID06_DownloadsReadyExport()
    {
        var job = _exports.Add("MEMBERSHIP");

        var file = await new DownloadExportQueryHandler(new TestActor(), _exports).Handle(new DownloadExportQuery(TestData.Tenant, job.Id, false), default);

        Assert.Equal("text/csv", file.ContentType);
    }

    [Fact, UnitCase("FN-059-02", "UTCID07", "A", Pre = "PAYMENT export; downloader lost financial permission", Input = "download",
        Return = "Refused", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN059_02_UTCID07_PaymentExportNeedsFinancialPermission()
    {
        var job = _exports.Add("PAYMENT");
        return Expect.Failure(() => new DownloadExportQueryHandler(new TestActor(), _exports).Handle(new DownloadExportQuery(TestData.Tenant, job.Id, false), default), 403, "FORBIDDEN");
    }

    // FN-060-02 Request and download activity log export
    [Fact, UnitCase("FN-060-02", "UTCID02", "N", Pre = "Ready activity log export", Input = "download audit export", Return = "File")]
    public async Task FN060_02_UTCID02_DownloadsAuditExport()
    {
        var job = _exports.Add("AUDIT");

        var file = await new DownloadExportQueryHandler(new TestActor(), _exports).Handle(new DownloadExportQuery(TestData.Tenant, job.Id, true), default);

        Assert.NotEmpty(file.Bytes);
    }
}
