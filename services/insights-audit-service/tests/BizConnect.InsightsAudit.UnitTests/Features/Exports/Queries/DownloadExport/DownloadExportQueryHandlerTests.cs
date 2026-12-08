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


}
