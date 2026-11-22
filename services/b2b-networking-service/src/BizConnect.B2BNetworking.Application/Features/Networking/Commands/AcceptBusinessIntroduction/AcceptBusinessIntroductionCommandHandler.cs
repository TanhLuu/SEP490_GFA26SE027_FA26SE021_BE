using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptBusinessIntroduction;

public sealed class AcceptBusinessIntroductionCommandHandler(NetworkingActions m) : IRequestHandler<AcceptBusinessIntroductionCommand, IntroductionView>
{
    public Task<IntroductionView> Handle(AcceptBusinessIntroductionCommand r, CancellationToken ct) => m.RespondIntroductionAsync(r.CompanyId, r.IntroductionId, true, ct);
}
