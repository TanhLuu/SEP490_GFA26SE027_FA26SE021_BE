using BizConnect.B2BNetworking.Domain;
using MediatR;

namespace BizConnect.B2BNetworking.Application.BusinessNeeds;

public sealed record GetMyBusinessNeedsQuery(Guid CompanyId, string? Status = null, string? NeedType = null,
    string? Keyword = null, int Page = 1, int PageSize = 20) : IRequest<PagedResult<BusinessNeedView>>;
public sealed record SearchBusinessNeedsQuery(Guid TenantId, string? Keyword = null, string? NeedType = null,
    Guid? CompanyId = null, int Page = 1, int PageSize = 20) : IRequest<PagedResult<BusinessNeedView>>;
public sealed record GetBusinessNeedQuery(Guid BusinessNeedId, Guid? OwnerCompanyId = null, Guid? TenantId = null) : IRequest<BusinessNeedView>;

public static class BusinessNeedQueryValidation
{
    public static void Validate(string? keyword, string? needType, int page, int pageSize, string? status = null)
    {
        _ = new Pagination(page, pageSize).Offset;
        if (keyword?.Length > 200 || needType is not null && !BusinessNeedPolicy.NeedTypes.Contains(needType) ||
            status is not null && !BusinessNeedPolicy.Statuses.Contains(status))
            throw new RequestFailure(400, "INVALID_NEED_SEARCH_FILTER");
    }
}

public sealed class GetMyBusinessNeedsHandler(ICurrentActor actor, IBusinessNeedRepository repository)
    : IRequestHandler<GetMyBusinessNeedsQuery, PagedResult<BusinessNeedView>>
{
    public Task<PagedResult<BusinessNeedView>> Handle(GetMyBusinessNeedsQuery request, CancellationToken ct)
    {
        BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
        BusinessNeedQueryValidation.Validate(request.Keyword, request.NeedType, request.Page, request.PageSize, request.Status);
        return repository.GetMineAsync(request, ct);
    }
}
public sealed class SearchBusinessNeedsHandler(ICurrentActor actor, IBusinessNeedRepository repository,
    IClock clock) : IRequestHandler<SearchBusinessNeedsQuery, PagedResult<BusinessNeedView>>
{
    public async Task<PagedResult<BusinessNeedView>> Handle(SearchBusinessNeedsQuery request, CancellationToken ct)
    {
        BusinessNeedQueryValidation.Validate(request.Keyword, request.NeedType, request.Page, request.PageSize);
        if (request.CompanyId == Guid.Empty) throw new RequestFailure(400, "INVALID_NEED_SEARCH_FILTER");
        var access = new DirectoryAccess(request.TenantId, actor.CompanyId, false);
        BusinessNeedAuthorization.RequireCompanyOwner(actor, actor.CompanyId ?? Guid.Empty);
        if (request.TenantId == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
        await BusinessNeedAuthorization.RequireActiveCompanyAsync(repository, access.CompanyId!.Value, ct);
        return await repository.SearchAsync(request, access.CompanyId.Value, clock.UtcNow, ct);
    }
}
public sealed class GetBusinessNeedHandler(ICurrentActor actor, IBusinessNeedRepository repository,
    IClock clock) : IRequestHandler<GetBusinessNeedQuery, BusinessNeedView>
{
    public async Task<BusinessNeedView> Handle(GetBusinessNeedQuery request, CancellationToken ct)
    {
        BusinessNeedView? need;
        if (request.OwnerCompanyId is { } owner && request.TenantId is null)
        {
            BusinessNeedAuthorization.RequireCompanyOwner(actor, owner);
            need = await repository.GetOwnedAsync(owner, request.BusinessNeedId, ct);
        }
        else if (request.TenantId is { } tenant && request.OwnerCompanyId is null)
        {
            var access = new DirectoryAccess(tenant, actor.CompanyId, false);
            BusinessNeedAuthorization.RequireCompanyOwner(actor, actor.CompanyId ?? Guid.Empty);
            if (tenant == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
            await BusinessNeedAuthorization.RequireActiveCompanyAsync(repository, access.CompanyId!.Value, ct);
            need = await repository.GetDiscoverableAsync(tenant, request.BusinessNeedId, access.CompanyId.Value, clock.UtcNow, ct);
        }
        else throw new RequestFailure(400, "INVALID_NEED_QUERY_SCOPE");
        return need ?? throw new RequestFailure(404, "BUSINESS_NEED_NOT_FOUND");
    }
}

