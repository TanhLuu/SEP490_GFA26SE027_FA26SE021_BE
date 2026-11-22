using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetRecommendedPosts;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Queries.GetRecommendedPosts;

public sealed class GetRecommendedPostsQueryHandlerTests
{
    private sealed class Posts : IRecommendedPostStore
    {
        public GetRecommendedPostsQuery? Asked;
        public Task<PagedResult<RecommendedPostView>> ListAsync(GetRecommendedPostsQuery query, CancellationToken ct)
        {
            Asked = query;
            return Task.FromResult(new PagedResult<RecommendedPostView>([], query.Page, query.PageSize, 0));
        }
    }

    private readonly Guid _company = Guid.NewGuid();
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Posts _posts = new();

    private Task<PagedResult<RecommendedPostView>> List(GetRecommendedPostsQuery query) =>
        new GetRecommendedPostsQueryHandler(_posts, TestActor.Owner(_company)).Handle(query, default);

    [Fact]
    public async Task OwnerAsksForRecommendedPostsInAssociation()
    {
        await List(new(_company, _tenant, 2, 10));

        Assert.Equal((_tenant, 2, 10), (_posts.Asked!.TenantId, _posts.Asked.Page, _posts.Asked.PageSize));
    }

    [Fact]
    public Task AssociationIsRequired() => Expect.Failure(() => List(new(_company, Guid.Empty)), "MATCHING_TENANT_REQUIRED");

    [Fact]
    public Task InvalidPageIsRejected() => Expect.Failure(() => List(new(_company, _tenant, 0)), "INVALID_PAGINATION");

    [Fact]
    public Task OtherCompanyIsRefused() => Expect.Failure(() => List(new(Guid.NewGuid(), _tenant)), "BUSINESS_NEED_OWNER_REQUIRED");
}
