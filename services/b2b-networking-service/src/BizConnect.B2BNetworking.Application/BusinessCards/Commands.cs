using MediatR;
using BizConnect.B2BNetworking.Application.Networking;
namespace BizConnect.B2BNetworking.Application.BusinessCards;

public sealed record RequestConnectionFromBusinessCardCommand(Guid CompanyId, string QrData, Guid TenantId, string? Reason = null) : IRequest<ConnectionView>;
public sealed class RequestConnectionFromBusinessCardHandler(BusinessCardResolver resolver, NetworkingMutations networking, ICurrentActor actor)
    : IRequestHandler<RequestConnectionFromBusinessCardCommand, ConnectionView>
{
    public async Task<ConnectionView> Handle(RequestConnectionFromBusinessCardCommand r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        var card = await resolver.ResolveAsync(r.QrData, ct);
        // Scanning selects a company; the normal workflow enforces membership, package and self-connection rules.
        return await networking.RequestAsync(new RequestConnectionCommand(r.CompanyId, card.CompanyId, r.TenantId, "DIRECT", null, r.Reason), ct);
    }
}
