using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.AcceptInvitation;

public sealed class AcceptInvitationCommandHandler(MembershipInvitationService invitations) : IRequestHandler<AcceptInvitationCommand, InvitationAcceptanceView>
{
    public Task<InvitationAcceptanceView> Handle(AcceptInvitationCommand request, CancellationToken cancellationToken)
        => invitations.AcceptAsync(request.CompanyId, request.InvitationId, cancellationToken);
}
