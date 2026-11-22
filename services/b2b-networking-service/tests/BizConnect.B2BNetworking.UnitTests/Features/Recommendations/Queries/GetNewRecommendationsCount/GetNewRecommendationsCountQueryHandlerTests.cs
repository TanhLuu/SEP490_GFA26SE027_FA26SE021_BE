using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNewRecommendationsCount;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Queries.GetNewRecommendationsCount;

public sealed class GetNewRecommendationsCountQueryHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private Task<NewRecommendationsCountView> Count(Guid? tenant = null) =>
        new GetNewRecommendationsCountQueryHandler(_w, _w.Store, _w.Limits, _w.Actor, _w.Recommendations()).Handle(new(_w.Owner, tenant ?? _w.Tenant), default);

    [Fact]
    public async Task CountsAcrossOwnPosts()
    {
        _w.Store.OwnNeeds.Add(_w.Need);
        _w.Store.Set = new(null, null, TestData.T0, [], _w.Need.Version, MatchingText.RecommendationVersionPrefix + "current");

        Assert.Equal(new NewRecommendationsCountView(_w.Tenant, 0, 0), await Count());
        Assert.Equal(1, _w.Store.OwnNeedReads);
    }

    [Fact]
    public async Task NonMemberSeesZeroWithoutReadingPosts()
    {
        _w.Eligible = false;

        Assert.Equal(new NewRecommendationsCountView(_w.Tenant, 0, 0), await Count());
        Assert.Equal(0, _w.Store.OwnNeedReads);
    }

    [Fact]
    public Task AssociationIsRequired() => Expect.Failure(() => Count(Guid.Empty), "MATCHING_TENANT_REQUIRED");
}
