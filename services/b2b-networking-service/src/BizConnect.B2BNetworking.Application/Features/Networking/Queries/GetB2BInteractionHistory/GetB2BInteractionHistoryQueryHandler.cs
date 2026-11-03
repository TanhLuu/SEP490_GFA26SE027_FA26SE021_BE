using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetB2BInteractionHistory;

public sealed class GetB2BInteractionHistoryQueryHandler(ICurrentActor actor, INetworkingStore repository) : IRequestHandler<GetB2BInteractionHistoryQuery, PagedResult<InteractionView>>
{
    public Task<PagedResult<InteractionView>> Handle(GetB2BInteractionHistoryQuery r, CancellationToken ct)
    {
        NetworkingQueryPolicy.Validate(actor, r.CompanyId, r.Page, r.PageSize);
        return repository.InteractionsAsync(r.CompanyId, r.Page, r.PageSize, ct);
    }
}
