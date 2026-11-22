using BizConnect.InsightsAudit.Application.Features.Exports.Queries.GetExports;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.Exports.Queries.GetExports;

public sealed class GetExportsQueryHandlerTests
{


    [Fact]
    public async Task ListsOwnExports()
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
