using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.DismissNeedRecommendation;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Commands.DismissNeedRecommendation;

/// <summary>
/// An owner hides one recommended company for one of its needs. The handler requires the owning actor, a valid
/// different recommended company and an owned need, then stores the personal dismissal and marks the need dirty
/// for refresh; invalid input and unrelated actors write nothing.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DismissNeedRecommendationCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private Task Dismiss(Guid need, Guid partner) =>
        new DismissNeedRecommendationCommandHandler(_w.Recommendations())
            .Handle(new(_w.Owner, need, partner), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerDismissesPartnerAndMarksNeedDirty()
    {
        await Dismiss(_w.Need.BusinessNeedId, _w.Partner.CompanyId);

        Assert.Equal((_w.Need.BusinessNeedId, _w.Partner.CompanyId, true), Assert.Single(_w.Store.Dismissals));
        Assert.Equal(TestData.T0, _w.Store.FeedbackStates[_w.Partner.CompanyId].DismissedAt);
        Assert.Equal(1, _w.Store.DirtyNeeds);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EmptyOrOwnCompanyPartnerIsRejected()
    {
        await Expect.Failure(() => Dismiss(_w.Need.BusinessNeedId, Guid.Empty), "INVALID_RECOMMENDED_COMPANY", 400);
        await Expect.Failure(() => Dismiss(_w.Need.BusinessNeedId, _w.Owner), "INVALID_RECOMMENDED_COMPANY", 400);

        Assert.Empty(_w.Store.Dismissals);
        Assert.Equal(0, _w.Store.DirtyNeeds);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonOwnerCannotDismissForCompany()
    {
        _w.Actor = TestActor.Owner(Guid.NewGuid());

        await Expect.Failure(() => Dismiss(_w.Need.BusinessNeedId, _w.Partner.CompanyId), "BUSINESS_NEED_OWNER_REQUIRED", 403);

        Assert.Empty(_w.Store.Dismissals);
        Assert.Equal(0, _w.Store.DirtyNeeds);
    }
}
