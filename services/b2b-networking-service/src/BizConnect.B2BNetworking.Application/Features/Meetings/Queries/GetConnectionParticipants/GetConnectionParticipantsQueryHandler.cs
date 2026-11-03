using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;
using BizConnect.B2BNetworking.Application.Features.Networking;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetConnectionParticipants;

public sealed class GetConnectionParticipantsQueryHandler(INetworkingStore connections, ICompanyRepresentativeDirectory representatives,
    ICurrentActor actor) : IRequestHandler<GetConnectionParticipantsQuery, IReadOnlyList<CompanyRepresentative>>
{
    public async Task<IReadOnlyList<CompanyRepresentative>> Handle(GetConnectionParticipantsQuery request, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, request.CompanyId);
        var connection = await connections.GetConnectionAsync(request.CompanyId, request.ConnectionId, ct)
            ?? throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
        if (connection.Status != ConnectionStatus.CONNECTED) throw new RequestFailure(409, "CONNECTION_NOT_CONNECTED");
        var counterpart = connection.CompanyAId == request.CompanyId ? connection.CompanyBId : connection.CompanyAId;
        return await representatives.GetAsync(counterpart, ct);
    }
}
