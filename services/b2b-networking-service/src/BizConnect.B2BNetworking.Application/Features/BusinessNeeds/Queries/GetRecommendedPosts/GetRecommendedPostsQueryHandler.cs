using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetRecommendedPosts;

public sealed class GetRecommendedPostsQueryHandler(IRecommendedPostStore repository, ICurrentActor actor)
    : IRequestHandler<GetRecommendedPostsQuery, PagedResult<RecommendedPostView>>
{
    public Task<PagedResult<RecommendedPostView>> Handle(GetRecommendedPostsQuery query, CancellationToken ct)
    {
        BusinessNeedAuthorization.RequireCompanyOwner(actor, query.CompanyId);
        _ = new Pagination(query.Page, query.PageSize).Offset;
        if (query.TenantId == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        if (query.ProductCategoryId == Guid.Empty) throw new RequestFailure(400, "INVALID_NEED_SEARCH_FILTER");
        return repository.ListAsync(query, ct);
    }
}
