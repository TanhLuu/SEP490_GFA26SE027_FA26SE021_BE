using MediatR;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.CancelInvitation;

public sealed class CancelInvitationCommandHandler(AccessInvitationService invitations) : IRequestHandler<CancelInvitationCommand, InvitationView>
{
    public Task<InvitationView> Handle(CancelInvitationCommand request, CancellationToken cancellationToken)
        => invitations.CancelAsync(request.InvitationId, request.Request, cancellationToken);
}
