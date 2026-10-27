using BizConnect.B2BNetworking.Domain;
using MediatR;
using BizConnect.B2BNetworking.Application.Networking;

namespace BizConnect.B2BNetworking.Application.Meetings;

public sealed record CompanyRepresentative(Guid CompanyId, Guid AccountId, string DisplayName);
public interface ICompanyRepresentativeDirectory
{
    Task<IReadOnlyList<CompanyRepresentative>> GetAsync(Guid company, CancellationToken ct);
}
public sealed record GetConnectionParticipantsQuery(Guid CompanyId, Guid ConnectionId) : IRequest<IReadOnlyList<CompanyRepresentative>>;
public sealed class ConnectionParticipantsHandler(INetworkingRepository connections, ICompanyRepresentativeDirectory representatives,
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
