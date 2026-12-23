using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnections;

public sealed class GetConnectionsQueryHandler(ICurrentActor actor, INetworkingStore repository) : IRequestHandler<GetConnectionsQuery, PagedResult<ConnectionView>>
{
    public Task<PagedResult<ConnectionView>> Handle(GetConnectionsQuery r, CancellationToken ct)
    {
        NetworkingQueryPolicy.Validate(actor, r.CompanyId, r.Page, r.PageSize, r.Status);
        if (r.Direction is not (null or "INCOMING" or "OUTGOING")) throw new RequestFailure(400, "INVALID_CONNECTION_DIRECTION");
        if (r.TenantId == Guid.Empty || r.Keyword?.Trim().Length > 200 || r.Messaging && (r.Status is not null || r.Direction is not null))
            throw new RequestFailure(400, "INVALID_NETWORKING_FILTER");
        return repository.ListConnectionsAsync(r.CompanyId, r.Status, r.Page, r.PageSize, ct, r.Direction, r.Keyword, r.TenantId, r.Messaging, actor.AccountId);
    }
}
