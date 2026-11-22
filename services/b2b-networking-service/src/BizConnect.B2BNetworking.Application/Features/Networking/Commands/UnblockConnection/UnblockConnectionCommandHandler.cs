using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.UnblockConnection;

public sealed class UnblockConnectionCommandHandler(NetworkingActions m) : IRequestHandler<UnblockConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(UnblockConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "CLOSED", r.ExpectedVersion, ct, "BLOCKED");
}
