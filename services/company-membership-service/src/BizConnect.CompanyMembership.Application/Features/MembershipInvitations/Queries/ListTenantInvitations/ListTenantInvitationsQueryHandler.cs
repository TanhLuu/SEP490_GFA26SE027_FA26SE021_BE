using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListTenantInvitations;

public sealed class ListTenantInvitationsQueryHandler(MembershipInvitationService invitations) : IRequestHandler<ListTenantInvitationsQuery, MembershipPage<MembershipInvitationView>>
{
    public Task<MembershipPage<MembershipInvitationView>> Handle(ListTenantInvitationsQuery request, CancellationToken cancellationToken)
        => invitations.AssociationListAsync(request.TenantId, request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
