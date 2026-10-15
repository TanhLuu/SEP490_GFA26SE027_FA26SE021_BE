using MediatR;

namespace BizConnect.B2BNetworking.Application.BusinessNeeds;

public sealed record RecommendedPostView(Guid BusinessNeedId, Guid CompanyId, string CompanyName,
    string Title, string Description, string NeedType, DateTimeOffset? RecommendedAt);
public sealed record GetRecommendedPostsQuery(Guid CompanyId, Guid TenantId, int Page = 1, int PageSize = 20)
    : IRequest<PagedResult<RecommendedPostView>>;
public interface IRecommendedPostRepository
{
    Task<PagedResult<RecommendedPostView>> ListAsync(GetRecommendedPostsQuery query, DateTimeOffset now, CancellationToken ct);
}
public sealed class RecommendedPostHandler(IRecommendedPostRepository repository, ICurrentActor actor, IClock clock)
    : IRequestHandler<GetRecommendedPostsQuery, PagedResult<RecommendedPostView>>
{
    public Task<PagedResult<RecommendedPostView>> Handle(GetRecommendedPostsQuery query, CancellationToken ct)
    {
        BusinessNeedAuthorization.RequireCompanyOwner(actor, query.CompanyId);
        _ = new Pagination(query.Page, query.PageSize).Offset;
        if (query.TenantId == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        return repository.ListAsync(query, clock.UtcNow, ct);
    }
}
