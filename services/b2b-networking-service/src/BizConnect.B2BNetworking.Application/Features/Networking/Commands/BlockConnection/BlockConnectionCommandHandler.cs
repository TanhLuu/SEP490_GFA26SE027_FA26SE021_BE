using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.BlockConnection;

public sealed class BlockConnectionCommandHandler(NetworkingActions m) : IRequestHandler<BlockConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(BlockConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "BLOCKED", r.ExpectedVersion, ct);
}
