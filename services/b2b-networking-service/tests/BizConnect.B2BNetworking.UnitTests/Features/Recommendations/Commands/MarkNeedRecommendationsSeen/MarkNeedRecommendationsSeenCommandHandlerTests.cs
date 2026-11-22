using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.MarkNeedRecommendationsSeen;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Commands.MarkNeedRecommendationsSeen;

public sealed class MarkNeedRecommendationsSeenCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();

    public MarkNeedRecommendationsSeenCommandHandlerTests() =>
        _w.Store.Set = new(null, null, TestData.T0, [], _w.Need.Version, MatchingText.RecommendationVersionPrefix + "current");

    private Task Seen(params Guid[] companies) =>
        new MarkNeedRecommendationsSeenCommandHandler(_w.Builder(), _w.Store, _w.Limits, _w.Actor, _w.Clock, _w.Recommendations())
            .Handle(new(_w.Owner, _w.Need.BusinessNeedId, _w.Tenant, companies), default);

    [Fact]
    public async Task PartnersNoLongerShownAreIgnored()
    {
        await Seen(Guid.NewGuid());

        Assert.Empty(Assert.Single(_w.Store.Seen));
    }

    [Fact]
    public Task EmptyListIsRejected() => Expect.Failure(() => Seen(), "INVALID_SEEN_RECOMMENDATIONS");

    [Fact]
    public Task DuplicatePartnerIsRejected()
    {
        var partner = Guid.NewGuid();
        return Expect.Failure(() => Seen(partner, partner), "INVALID_SEEN_RECOMMENDATIONS");
    }

    [Fact]
    public Task EmptyPartnerIdIsRejected() => Expect.Failure(() => Seen(Guid.Empty), "INVALID_SEEN_RECOMMENDATIONS");

    [Fact]
    public async Task PostOutsideAssociationIsRefused()
    {
        _w.Eligible = false;

        await Expect.Failure(() => Seen(Guid.NewGuid()), "MATCHING_NEED_TENANT_SCOPE_REQUIRED");
        Assert.Empty(_w.Store.Seen);
    }
}
