using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.CreateInvitation;

public sealed class CreateInvitationCommandHandler(MembershipInvitationService invitations) : IRequestHandler<CreateInvitationCommand, MembershipInvitationView>
{
    public Task<MembershipInvitationView> Handle(CreateInvitationCommand request, CancellationToken cancellationToken)
        => invitations.CreateAsync(request.TenantId, request.Input, cancellationToken);
}
