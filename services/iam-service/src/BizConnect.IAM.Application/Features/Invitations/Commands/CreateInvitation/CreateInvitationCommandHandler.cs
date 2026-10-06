using MediatR;

namespace BizConnect.IAM.Application.Features.Invitations.Commands.CreateInvitation;

public sealed class CreateInvitationCommandHandler(AccessInvitationService invitations) : IRequestHandler<CreateInvitationCommand, InvitationView>
{
    public Task<InvitationView> Handle(CreateInvitationCommand request, CancellationToken cancellationToken)
        => invitations.CreateAsync(request.Request, cancellationToken);
}
