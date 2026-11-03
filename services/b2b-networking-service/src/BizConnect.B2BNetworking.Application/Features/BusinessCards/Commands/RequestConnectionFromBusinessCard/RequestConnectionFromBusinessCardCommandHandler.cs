using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;
using BizConnect.B2BNetworking.Application.Common;
using MediatR;
using BizConnect.B2BNetworking.Application.Features.Networking;

namespace BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;

public sealed class RequestConnectionFromBusinessCardCommandHandler(BusinessCardResolver resolver, ConnectionRequestActions requests, ICurrentActor actor)
    : IRequestHandler<RequestConnectionFromBusinessCardCommand, ConnectionView>
{
    public async Task<ConnectionView> Handle(RequestConnectionFromBusinessCardCommand r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        // The resolver confirms the scanned company is active and in a B2B package before it is offered.
        var card = await resolver.ResolveAsync(r.QrData, ct);
        // Scanning selects a company; the normal workflow enforces membership, package and self-connection rules.
        return await requests.RequestAsync(new RequestConnectionCommand(r.CompanyId, card.CompanyId, r.TenantId, "DIRECT", null, r.Reason), ct);
    }
}
