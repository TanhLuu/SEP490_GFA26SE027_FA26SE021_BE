using MediatR;
namespace BizConnect.B2BNetworking.Application.Networking;

public sealed class SendAssociationIntroductionHandler(NetworkingMutations m) : IRequestHandler<SendAssociationIntroductionCommand, IntroductionView>
{
    public Task<IntroductionView> Handle(SendAssociationIntroductionCommand r, CancellationToken ct) => m.AssociationAsync(r, ct);
}
public sealed class SendBusinessIntroductionHandler(NetworkingMutations m) : IRequestHandler<SendBusinessIntroductionCommand, IntroductionView>
{
    public Task<IntroductionView> Handle(SendBusinessIntroductionCommand r, CancellationToken ct) => m.BusinessAsync(r, ct);
}
public sealed class AcceptBusinessIntroductionHandler(NetworkingMutations m) : IRequestHandler<AcceptBusinessIntroductionCommand, IntroductionView>
{
    public Task<IntroductionView> Handle(AcceptBusinessIntroductionCommand r, CancellationToken ct) => m.RespondIntroductionAsync(r.CompanyId, r.IntroductionId, true, ct);
}
public sealed class DeclineBusinessIntroductionHandler(NetworkingMutations m) : IRequestHandler<DeclineBusinessIntroductionCommand, IntroductionView>
{
    public Task<IntroductionView> Handle(DeclineBusinessIntroductionCommand r, CancellationToken ct) => m.RespondIntroductionAsync(r.CompanyId, r.IntroductionId, false, ct);
}
public sealed class RequestConnectionHandler(NetworkingMutations m) : IRequestHandler<RequestConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(RequestConnectionCommand r, CancellationToken ct) => m.RequestAsync(r, ct);
}
public sealed class AcceptConnectionHandler(NetworkingMutations m) : IRequestHandler<AcceptConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(AcceptConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "CONNECTED", r.ExpectedVersion, r.Reason, ct);
}
public sealed class DeclineConnectionHandler(NetworkingMutations m) : IRequestHandler<DeclineConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(DeclineConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "DECLINED", r.ExpectedVersion, r.Reason, ct);
}
public sealed class CloseConnectionHandler(NetworkingMutations m) : IRequestHandler<CloseConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(CloseConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "CLOSED", r.ExpectedVersion, r.Reason, ct);
}
public sealed class BlockConnectionHandler(NetworkingMutations m) : IRequestHandler<BlockConnectionCommand, ConnectionView>
{
    public Task<ConnectionView> Handle(BlockConnectionCommand r, CancellationToken ct) => m.TransitionAsync(r.CompanyId, r.ConnectionId, "BLOCKED", r.ExpectedVersion, r.Reason, ct);
}

