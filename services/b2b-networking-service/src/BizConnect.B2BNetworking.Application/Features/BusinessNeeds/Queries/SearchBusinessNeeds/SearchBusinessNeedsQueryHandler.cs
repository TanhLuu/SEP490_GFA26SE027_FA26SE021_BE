using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;

public sealed class SearchBusinessNeedsQueryHandler(ICurrentActor actor, IBusinessNeedStore repository) : IRequestHandler<SearchBusinessNeedsQuery, PagedResult<BusinessNeedView>>
{
    public async Task<PagedResult<BusinessNeedView>> Handle(SearchBusinessNeedsQuery request, CancellationToken ct)
    {
        BusinessNeedQueryValidation.Validate(request.Keyword, request.NeedType, request.Page, request.PageSize);
        if (request.CompanyId == Guid.Empty || request.ProductCategoryId == Guid.Empty) throw new RequestFailure(400, "INVALID_NEED_SEARCH_FILTER");
        var access = new DirectoryAccess(request.TenantId, actor.CompanyId);
        BusinessNeedAuthorization.RequireCompanyOwner(actor, actor.CompanyId ?? Guid.Empty);
        if (request.TenantId == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
        await BusinessNeedAuthorization.RequireActiveCompanyAsync(repository, access.CompanyId!.Value, ct);
        return await repository.SearchAsync(request, access.CompanyId.Value, ct);
    }
}
