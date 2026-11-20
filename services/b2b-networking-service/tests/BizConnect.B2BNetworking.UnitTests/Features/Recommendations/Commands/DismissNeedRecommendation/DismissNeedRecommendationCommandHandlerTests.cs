using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.DismissNeedRecommendation;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Commands.DismissNeedRecommendation;

public sealed class DismissNeedRecommendationCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private Task Dismiss(Guid need, Guid partner) =>
        new DismissNeedRecommendationCommandHandler(_w.Recommendations()).Handle(new(_w.Owner, need, partner), default);

    [Fact]
    public async Task PartnerIsHiddenAndListRefilled()
    {
        await Dismiss(_w.Need.BusinessNeedId, _w.Partner.CompanyId);

        Assert.Equal((_w.Need.BusinessNeedId, _w.Partner.CompanyId, true), Assert.Single(_w.Store.Dismissals));
        Assert.Equal(1, _w.Store.DirtyNeeds);
    }

    [Fact]
    public Task OwnCompanyCannotBeDismissed() => Expect.Failure(() => Dismiss(_w.Need.BusinessNeedId, _w.Owner), "INVALID_RECOMMENDED_COMPANY");

    [Fact]
    public Task UnknownPostIsNotFound() => Expect.Failure(() => Dismiss(Guid.NewGuid(), _w.Partner.CompanyId), "MATCHING_NEED_NOT_FOUND");
}
