using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineBusinessIntroduction;

public sealed class DeclineBusinessIntroductionCommandHandler(NetworkingActions m) : IRequestHandler<DeclineBusinessIntroductionCommand, IntroductionView>
{
    public Task<IntroductionView> Handle(DeclineBusinessIntroductionCommand r, CancellationToken ct) => m.RespondIntroductionAsync(r.CompanyId, r.IntroductionId, false, ct);
}
