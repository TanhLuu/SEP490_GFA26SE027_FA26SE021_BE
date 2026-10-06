using MediatR;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.ResendInvitation;

public sealed class ResendInvitationCommandHandler(AccessInvitationService invitations) : IRequestHandler<ResendInvitationCommand, InvitationView>
{
    public Task<InvitationView> Handle(ResendInvitationCommand request, CancellationToken cancellationToken)
        => invitations.ResendAsync(request.InvitationId, request.Request, cancellationToken);
}
