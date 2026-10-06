using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.GetTenantInvitation;

public sealed class GetTenantInvitationQueryHandler(MembershipInvitationService invitations) : IRequestHandler<GetTenantInvitationQuery, MembershipInvitationView>
{
    public Task<MembershipInvitationView> Handle(GetTenantInvitationQuery request, CancellationToken cancellationToken)
        => invitations.AssociationGetAsync(request.TenantId, request.InvitationId, cancellationToken);
}
