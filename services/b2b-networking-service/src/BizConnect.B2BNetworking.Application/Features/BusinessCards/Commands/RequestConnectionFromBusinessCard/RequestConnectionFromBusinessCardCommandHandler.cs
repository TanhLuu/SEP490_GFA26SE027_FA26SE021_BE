using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;
using BizConnect.B2BNetworking.Application.Common;
using MediatR;
using BizConnect.B2BNetworking.Application.Features.Networking;

namespace BizConnect.B2BNetworking.Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard;

public sealed class RequestConnectionFromBusinessCardCommandHandler(BusinessCardResolver resolver, ISender sender, ICurrentActor actor)
    : IRequestHandler<RequestConnectionFromBusinessCardCommand, ConnectionView>
{
    public async Task<ConnectionView> Handle(RequestConnectionFromBusinessCardCommand r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        var card = await resolver.ResolveAsync(r.QrData, ct);
        // Scanning selects a company; the normal workflow enforces membership, package and self-connection rules.
        return await sender.Send(new RequestConnectionCommand(r.CompanyId, card.CompanyId, r.TenantId, "DIRECT", null, r.Reason), ct);
    }
}
