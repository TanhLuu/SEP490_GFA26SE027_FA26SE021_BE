using BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExports;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Queries;

public sealed class GetExportsTests
{
    // FN-060-03 View and download earlier exports
    [Fact, UnitCase("FN-060-03", "UTCID01", "N", Pre = "Admin with INSIGHTS_EXPORT; an activity log export and a report export exist",
        Input = "List exports of the association", Return = "Both files; only the caller's own exports, at most 50")]
    public async Task FN060_03_UTCID01_ListsOwnExports()
    {
        var actor = new TestActor();
        var exports = new FakeExportStore();
        exports.Add("AUDIT");
        exports.Add("MEMBERSHIP");

        var list = await new GetExportsQueryHandler(actor, exports).Handle(new GetExportsQuery(TestData.Tenant), default);

        Assert.Equal(2, list.Count);
        Assert.Equal(((Guid?)TestData.Tenant, actor.AccountId!.Value, GetExportsQueryHandler.Limit), exports.Listed!.Value);
    }
}
