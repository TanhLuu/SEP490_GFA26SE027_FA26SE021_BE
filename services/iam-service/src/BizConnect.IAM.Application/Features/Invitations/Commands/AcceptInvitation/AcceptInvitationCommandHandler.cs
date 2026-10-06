using MediatR;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.AcceptInvitation;

public sealed class AcceptInvitationCommandHandler(AccessInvitationService invitations) : IRequestHandler<AcceptInvitationCommand, InvitationAcceptance>
{
    public Task<InvitationAcceptance> Handle(AcceptInvitationCommand request, CancellationToken cancellationToken)
        => invitations.AcceptAsync(request.Request.Token, cancellationToken);
}
