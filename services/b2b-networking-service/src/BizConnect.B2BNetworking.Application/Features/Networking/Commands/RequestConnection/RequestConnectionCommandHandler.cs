using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;

public sealed class RequestConnectionCommandHandler(ConnectionRequestActions requests) : IRequestHandler<RequestConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(RequestConnectionCommand r, CancellationToken ct) => requests.RequestAsync(r, ct);
}
