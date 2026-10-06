using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CancelInvitation;

public sealed class CancelInvitationCommandHandler(MembershipInvitationService invitations) : IRequestHandler<CancelInvitationCommand, MembershipInvitationView>
{
    public Task<MembershipInvitationView> Handle(CancelInvitationCommand request, CancellationToken cancellationToken)
        => invitations.CancelAsync(request.TenantId, request.InvitationId, cancellationToken);
}
