using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptConnection;

public sealed class AcceptConnectionCommandHandler(NetworkingActions m) : IRequestHandler<AcceptConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(AcceptConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "CONNECTED", r.ExpectedVersion, ct);
}
