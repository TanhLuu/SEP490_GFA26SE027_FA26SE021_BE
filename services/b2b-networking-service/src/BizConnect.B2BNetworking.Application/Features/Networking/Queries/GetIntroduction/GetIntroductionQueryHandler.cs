using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetIntroduction;

public sealed class GetIntroductionQueryHandler(ICurrentActor actor, INetworkingStore repository) : IRequestHandler<GetIntroductionQuery, IntroductionView>
{
    public async Task<IntroductionView> Handle(GetIntroductionQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        return await repository.GetIntroductionViewAsync(r.CompanyId, r.IntroductionId, ct) ?? throw new RequestFailure(404, "INTRODUCTION_NOT_FOUND");
    }
}
