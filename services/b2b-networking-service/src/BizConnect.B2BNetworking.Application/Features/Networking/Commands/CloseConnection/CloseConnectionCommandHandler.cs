using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.CloseConnection;

public sealed class CloseConnectionCommandHandler(NetworkingActions m) : IRequestHandler<CloseConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(CloseConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "CLOSED", r.ExpectedVersion, ct);
}
