using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;

public sealed class GetMyBusinessNeedsQueryHandler(ICurrentActor actor, IBusinessNeedStore repository)
    : IRequestHandler<GetMyBusinessNeedsQuery, PagedResult<BusinessNeedView>>
{
    public Task<PagedResult<BusinessNeedView>> Handle(GetMyBusinessNeedsQuery request, CancellationToken ct)
    {
        BusinessNeedAuthorization.RequireCompanyOwner(actor, request.CompanyId);
        BusinessNeedQueryValidation.Validate(request.Keyword, request.NeedType, request.Page, request.PageSize, request.Status);
        if (request.ProductCategoryId == Guid.Empty) throw new RequestFailure(400, "INVALID_NEED_SEARCH_FILTER");
        return repository.GetMineAsync(request, ct);
    }
}
