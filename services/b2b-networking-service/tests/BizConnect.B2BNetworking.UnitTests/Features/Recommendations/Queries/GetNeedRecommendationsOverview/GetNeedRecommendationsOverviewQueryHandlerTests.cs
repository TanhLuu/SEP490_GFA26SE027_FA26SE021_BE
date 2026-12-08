using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendationsOverview;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Queries.GetNeedRecommendationsOverview;

public sealed class GetNeedRecommendationsOverviewQueryHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private Task<PagedResult<NeedRecommendationsSummary>> Read(Guid? tenant = null, int perNeed = 3) =>
        new GetNeedRecommendationsOverviewQueryHandler(_w, _w.Store, _w.Limits, _w.Actor, _w.Recommendations())
            .Handle(new(_w.Owner, tenant ?? _w.Tenant, PerNeed: perNeed), default);

    [Fact]
    public async Task EachPostShowsItsList()
    {
        _w.Store.OwnNeeds.Add(_w.Need);
        _w.Store.Set = new(null, null, TestData.T0, [], _w.Need.Version, MatchingText.RecommendationVersionPrefix + "current");

        var summary = Assert.Single((await Read()).Items);

        Assert.Equal((_w.Need.BusinessNeedId, "BUY", 0), (summary.BusinessNeedId, summary.NeedType, summary.NewCount));
    }

    [Fact]
    public async Task CompanyWithoutPostsGetsEmptyPage() => Assert.Empty((await Read()).Items);
}
