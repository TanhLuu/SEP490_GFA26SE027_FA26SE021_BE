using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RestoreNeedRecommendation;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Commands.RestoreNeedRecommendation;

public sealed class RestoreNeedRecommendationCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private Task Restore(Guid partner) =>
        new RestoreNeedRecommendationCommandHandler(_w.Recommendations()).Handle(new(_w.Owner, _w.Need.BusinessNeedId, partner), default);

    [Fact]
    public async Task DismissedPartnerComesBack()
    {
        await Restore(_w.Partner.CompanyId);

        Assert.False(Assert.Single(_w.Store.Dismissals).Dismissed);
        Assert.Equal(1, _w.Store.DirtyNeeds);
    }

    [Fact]
    public Task EmptyPartnerIsRejected() => Expect.Failure(() => Restore(Guid.Empty), "INVALID_RECOMMENDED_COMPANY");

    [Fact]
    public Task EmptyNeedIsRejected() =>
        Assert.ThrowsAsync<Application.Common.RequestFailure>(() => new RestoreNeedRecommendationCommandHandler(_w.Recommendations()).Handle(new(_w.Owner, Guid.Empty, _w.Partner.CompanyId), default));
}
