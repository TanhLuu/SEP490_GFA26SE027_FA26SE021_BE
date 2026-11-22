using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineConnection;

public sealed class DeclineConnectionCommandHandler(NetworkingActions m) : IRequestHandler<DeclineConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(DeclineConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "DECLINED", r.ExpectedVersion, ct);
}
