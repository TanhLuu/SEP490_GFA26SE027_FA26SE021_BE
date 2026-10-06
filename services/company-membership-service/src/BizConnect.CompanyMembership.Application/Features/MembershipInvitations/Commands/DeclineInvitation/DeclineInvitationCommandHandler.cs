using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DeclineInvitation;

public sealed class DeclineInvitationCommandHandler(MembershipInvitationService invitations) : IRequestHandler<DeclineInvitationCommand, MembershipInvitationView>
{
    public Task<MembershipInvitationView> Handle(DeclineInvitationCommand request, CancellationToken cancellationToken)
        => invitations.DeclineAsync(request.CompanyId, request.InvitationId, cancellationToken);
}
