using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.DownloadExport;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Queries.DownloadExport;

/// <summary>
/// A file is handed only to the account that exported it, and only while that account may still read the activity log.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DownloadExportQueryHandlerTests
{
    private readonly FakeExportStore _exports = new();
    private readonly TestActor _owner = new();

    private Task<ExportDownload> Download(Guid id) =>
        new DownloadExportQueryHandler(_owner, _exports).Handle(new(TestData.Tenant, id), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerDownloadsOwnFile()
    {
        var job = _exports.Add(_owner.AccountId!.Value);

        var file = await Download(job.Id);

        Assert.Equal(("nhat-ky.xlsx", "sha256"), (file.FileName, file.Checksum));
        Assert.Equal(job.Id, Assert.Single(_exports.Downloads));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AnotherAccountsExportIsNotFound()
    {
        var job = _exports.Add(Guid.NewGuid());

        await Expect.Failure(() => Download(job.Id), 404, "EXPORT_NOT_FOUND");

        Assert.Empty(_exports.Downloads);
    }

    [Trait("Type", "A")]
    [Fact]
    // Rechecked at download: a permission removed after the export was queued blocks the file.
    public async Task ActivityLogPermissionIsCheckedAgain()
    {
        _owner.Only("INSIGHTS_EXPORT", "INSIGHTS_REPORT_READ");
        var job = _exports.Add(_owner.AccountId!.Value);

        await Expect.Failure(() => Download(job.Id), 403, "FORBIDDEN");

        Assert.Empty(_exports.Downloads);
    }
}
