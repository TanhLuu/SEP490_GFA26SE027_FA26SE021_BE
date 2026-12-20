using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Queries.DownloadExport;

/// <summary>
/// A file is handed only to the account that exported it, and only while that account still holds the permission of the
/// stored report family (payment needs finance) or of the activity log.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DownloadExportQueryHandlerTests
{
    private readonly FakeExportStore _exports = new();
    private readonly TestActor _owner = new();

    private Task<ExportDownload> Download(Guid id, bool audit = false, TestActor? actor = null) =>
        new DownloadExportQueryHandler(actor ?? _owner, _exports).Handle(new(TestData.Tenant, id, audit), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerDownloadsOwnReport()
    {
        var job = _exports.Add("MEMBERSHIP", _owner.AccountId!.Value);

        var file = await Download(job.Id);

        Assert.Equal(("report.xlsx", "sha256"), (file.FileName, file.Checksum));
        Assert.Equal(job.Id, Assert.Single(_exports.Downloads));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AnotherAccountsExportIsNotFound()
    {
        var job = _exports.Add("MEMBERSHIP", Guid.NewGuid());

        await Expect.Failure(() => Download(job.Id), 404, "EXPORT_NOT_FOUND");

        Assert.Empty(_exports.Downloads);
    }

    [Trait("Type", "A")]
    [Theory]
    // Rechecked at download: a permission removed after the export was queued blocks the file.
    [InlineData("PAYMENT", false)]
    [InlineData("AUDIT", true)]
    public async Task PermissionOfTheStoredExportIsCheckedAgain(string kind, bool audit)
    {
        _owner.Only("INSIGHTS_EXPORT", "INSIGHTS_REPORT_READ");
        var job = _exports.Add(kind, _owner.AccountId!.Value);

        await Expect.Failure(() => Download(job.Id, audit), 403, "FORBIDDEN");

        Assert.Empty(_exports.Downloads);
    }
}
