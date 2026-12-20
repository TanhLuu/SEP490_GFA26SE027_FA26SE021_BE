using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RestoreNeedRecommendation;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Commands.RestoreNeedRecommendation;

/// <summary>
/// An owner restores a previously dismissed recommendation for one of its needs. The handler clears the personal
/// dismissal and marks the need dirty for refresh; invalid partner, unknown need and non-owner callers write nothing.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RestoreNeedRecommendationCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private Task Restore(Guid need, Guid partner) =>
        new RestoreNeedRecommendationCommandHandler(_w.Recommendations())
            .Handle(new(_w.Owner, need, partner), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerRestoresDismissedPartnerAndMarksNeedDirty()
    {
        _w.Store.FeedbackStates[_w.Partner.CompanyId] = new(TestData.T0, null, TestData.T0);

        await Restore(_w.Need.BusinessNeedId, _w.Partner.CompanyId);

        Assert.Equal((_w.Need.BusinessNeedId, _w.Partner.CompanyId, false), Assert.Single(_w.Store.Dismissals));
        Assert.Null(_w.Store.FeedbackStates[_w.Partner.CompanyId].DismissedAt);
        Assert.Equal(1, _w.Store.DirtyNeeds);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EmptyOrOwnCompanyPartnerIsRejected()
    {
        await Expect.Failure(() => Restore(_w.Need.BusinessNeedId, Guid.Empty), "INVALID_RECOMMENDED_COMPANY", 400);
        await Expect.Failure(() => Restore(_w.Need.BusinessNeedId, _w.Owner), "INVALID_RECOMMENDED_COMPANY", 400);

        Assert.Empty(_w.Store.Dismissals);
        Assert.Equal(0, _w.Store.DirtyNeeds);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonOwnerCannotRestoreForCompany()
    {
        _w.Actor = TestActor.Owner(Guid.NewGuid());

        await Expect.Failure(() => Restore(_w.Need.BusinessNeedId, _w.Partner.CompanyId), "BUSINESS_NEED_OWNER_REQUIRED", 403);

        Assert.Empty(_w.Store.Dismissals);
        Assert.Equal(0, _w.Store.DirtyNeeds);
    }
}
