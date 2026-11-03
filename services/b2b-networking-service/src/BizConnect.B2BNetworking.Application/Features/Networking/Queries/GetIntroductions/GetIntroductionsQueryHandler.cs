using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetIntroductions;

public sealed class GetIntroductionsQueryHandler(ICurrentActor actor, INetworkingStore repository) : IRequestHandler<GetIntroductionsQuery, PagedResult<IntroductionView>>
{
    public Task<PagedResult<IntroductionView>> Handle(GetIntroductionsQuery r, CancellationToken ct)
    {
        NetworkingQueryPolicy.Validate(actor, r.CompanyId, r.Page, r.PageSize, r.Status, true);
        return repository.ListIntroductionsAsync(r.CompanyId, r.Status, r.Page, r.PageSize, ct);
    }
}
