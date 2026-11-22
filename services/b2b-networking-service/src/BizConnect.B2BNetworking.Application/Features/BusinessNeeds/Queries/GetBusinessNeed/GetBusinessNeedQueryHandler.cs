using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetBusinessNeed;

public sealed class GetBusinessNeedQueryHandler(ICurrentActor actor, IBusinessNeedStore repository) : IRequestHandler<GetBusinessNeedQuery, BusinessNeedView>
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
            var access = new DirectoryAccess(tenant, actor.CompanyId);
            BusinessNeedAuthorization.RequireCompanyOwner(actor, actor.CompanyId ?? Guid.Empty);
            if (tenant == Guid.Empty) throw new RequestFailure(400, "INVALID_TENANT");
            await BusinessNeedAuthorization.RequireActiveCompanyAsync(repository, access.CompanyId!.Value, ct);
            need = await repository.GetDiscoverableAsync(tenant, request.BusinessNeedId, access.CompanyId.Value, ct);
        }
        else throw new RequestFailure(400, "INVALID_NEED_QUERY_SCOPE");
        return need ?? throw new RequestFailure(404, "BUSINESS_NEED_NOT_FOUND");
    }
}
