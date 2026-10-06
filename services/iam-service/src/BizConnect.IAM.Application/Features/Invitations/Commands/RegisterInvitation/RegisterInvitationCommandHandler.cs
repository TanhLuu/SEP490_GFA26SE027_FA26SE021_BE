using MediatR;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.RegisterInvitation;

public sealed class RegisterInvitationCommandHandler(AccessInvitationService invitations) : IRequestHandler<RegisterInvitationCommand, InvitationAcceptance>
{
    public Task<InvitationAcceptance> Handle(RegisterInvitationCommand request, CancellationToken cancellationToken)
        => invitations.RegisterAsync(request.Request, cancellationToken);
}
