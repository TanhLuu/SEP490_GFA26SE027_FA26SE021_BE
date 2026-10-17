using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application.BusinessNeeds;

public sealed record SavedPostView(Guid SavedPostId, Guid BusinessNeedId, DateTimeOffset SavedAt, string Title);
public sealed record SavePostCommand(Guid CompanyId, Guid BusinessNeedId) : IRequest<SavedPostView>;
public sealed record RemoveSavedPostCommand(Guid CompanyId, Guid SavedPostId) : IRequest<Unit>;
public sealed record GetSavedPostsQuery(Guid CompanyId, int Page = 1, int PageSize = 20, Guid? TenantId = null) : IRequest<PagedResult<SavedPostView>>;
public interface ISavedPostRepository
{
    Task<bool> VisibleAsync(Guid company, Guid post, DateTimeOffset now, CancellationToken ct);
    Task<bool> ExistsAsync(Guid account, Guid company, Guid post, CancellationToken ct);
    Task<SavedPost?> FindAsync(Guid account, Guid company, Guid id, CancellationToken ct);
    void Add(SavedPost post);
    void Remove(SavedPost post);
    Task<PagedResult<SavedPostView>> ListAsync(Guid account, Guid company, DateTimeOffset now, int page, int size, CancellationToken ct, Guid? tenantId = null);
}
public sealed class SavedPostHandler(ICurrentActor actor, ISavedPostRepository repository, IBusinessNeedUnitOfWork work, IClock clock) :
    IRequestHandler<SavePostCommand, SavedPostView>, IRequestHandler<RemoveSavedPostCommand, Unit>,
    IRequestHandler<GetSavedPostsQuery, PagedResult<SavedPostView>>
{
    public Task<SavedPostView> Handle(SavePostCommand request, CancellationToken ct)
    {
        var account = BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
        return work.ExecuteAsync(async token =>
        {
            if (!await repository.VisibleAsync(request.CompanyId, request.BusinessNeedId, clock.UtcNow, token))
                throw new RequestFailure(404, "SAVED_POST_NOT_VISIBLE");
            if (await repository.ExistsAsync(account, request.CompanyId, request.BusinessNeedId, token))
                throw new RequestFailure(409, "DUPLICATE_SAVED_POST");
            var post = SavedPost.Create(account, request.CompanyId, request.BusinessNeedId, clock.UtcNow);
            repository.Add(post);
            return new SavedPostView(post.SavedPostId, post.BusinessNeedId, post.SavedAt, "");
        }, ct);
    }
    public Task<Unit> Handle(RemoveSavedPostCommand request, CancellationToken ct)
    {
        var account = BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
        return work.ExecuteAsync(async token =>
        {
            var post = await repository.FindAsync(account, request.CompanyId, request.SavedPostId, token)
                ?? throw new RequestFailure(404, "SAVED_POST_NOT_FOUND");
            repository.Remove(post); return Unit.Value;
        }, ct);
    }
    public Task<PagedResult<SavedPostView>> Handle(GetSavedPostsQuery request, CancellationToken ct)
    {
        var account = BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
        _ = new Pagination(request.Page, request.PageSize).Offset;
        if (request.TenantId == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
        return repository.ListAsync(account, request.CompanyId, clock.UtcNow, request.Page, request.PageSize, ct, request.TenantId);
    }
}
