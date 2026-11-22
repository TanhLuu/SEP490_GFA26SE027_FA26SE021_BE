using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnection;

public sealed class GetConnectionQueryHandler(ICurrentActor actor, INetworkingStore repository) : IRequestHandler<GetConnectionQuery, ConnectionDetailView>
{
    public async Task<ConnectionDetailView> Handle(GetConnectionQuery r, CancellationToken ct)
    {
        NetworkingQueryPolicy.Validate(actor, r.CompanyId, r.ContextPage, r.ContextPageSize);
        return await repository.GetConnectionViewAsync(r.CompanyId, r.ConnectionId, r.ContextPage, r.ContextPageSize, ct) ?? throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
    }
}
