using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExport;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Queries.GetExport;

public sealed class GetExportQueryHandlerTests
{
    private readonly FakeExportStore _exports = new();

    private Task<ExportStatus> Get(Guid id, bool audit = false, TestActor? actor = null) =>
        new GetExportQueryHandler(actor ?? new TestActor(), _exports).Handle(new(TestData.Tenant, id, audit), default);

    [Fact]
    public async Task ShowsReportExportStatus()
    {
        var job = _exports.Add("MEMBERSHIP");

        Assert.Equal(job, await Get(job.Id));
    }

    [Fact]
    public Task UnknownExportIsNotFound() => Expect.Failure(() => Get(Guid.NewGuid()), 404, "EXPORT_NOT_FOUND");

    [Fact]
    public Task RetiredReportIsGone() => Expect.Failure(() => Get(_exports.Add("COMMUNICATION").Id), 410, "REPORT_NOT_SUPPORTED");

    [Fact]
    public Task ActorWithoutExportPermissionIsRefused() =>
        Expect.Failure(() => Get(_exports.Add("MEMBERSHIP").Id, actor: new TestActor { Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" } }), 403, "FORBIDDEN");
}
