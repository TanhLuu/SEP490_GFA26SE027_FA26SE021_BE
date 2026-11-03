using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.WithdrawConnection;

public sealed class WithdrawConnectionCommandHandler(NetworkingActions m) : IRequestHandler<WithdrawConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(WithdrawConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "CANCELLED", r.ExpectedVersion, ct);
}
