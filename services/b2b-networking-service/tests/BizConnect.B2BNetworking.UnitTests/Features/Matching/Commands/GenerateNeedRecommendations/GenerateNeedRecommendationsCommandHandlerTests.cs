using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Matching.Commands.GenerateNeedRecommendations;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching.Commands.GenerateNeedRecommendations;

public sealed class GenerateNeedRecommendationsCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private Task<RecommendationsView> Generate(Guid? need = null, Guid? tenant = null, int? topK = null) =>
        new GenerateNeedRecommendationsCommandHandler(_w.Builder(), _w.Limits, _w.Matching())
            .Handle(new(_w.Owner, need ?? _w.Need.BusinessNeedId, tenant ?? _w.Tenant, topK), default);

    [Fact]
    public async Task OwnerRunsMatchingForPost()
    {
        var view = await Generate();

        Assert.Equal((_w.Tenant, _w.Need.BusinessNeedId), (view.TenantId, view.SubjectId));
        Assert.Equal(1, _w.Ai.Calls);
        Assert.Single(_w.Store.Saved);
    }

    [Fact]
    public Task UnknownPostIsNotFound() => Expect.Failure(() => Generate(Guid.NewGuid()), "MATCHING_NEED_NOT_FOUND");

    [Fact]
    public Task AssociationIsRequired() => Expect.Failure(() => Generate(tenant: Guid.Empty), "MATCHING_TENANT_REQUIRED");

    [Fact]
    public Task OtherCompanyCannotRun()
    {
        _w.Actor = TestActor.Owner(Guid.NewGuid());
        return Expect.Failure(() => Generate(), "BUSINESS_NEED_OWNER_REQUIRED");
    }
}
