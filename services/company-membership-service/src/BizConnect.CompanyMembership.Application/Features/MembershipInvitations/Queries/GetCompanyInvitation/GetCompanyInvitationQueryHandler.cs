using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.GetCompanyInvitation;

public sealed class GetCompanyInvitationQueryHandler(MembershipInvitationService invitations) : IRequestHandler<GetCompanyInvitationQuery, MembershipInvitationView>
{
    public Task<MembershipInvitationView> Handle(GetCompanyInvitationQuery request, CancellationToken cancellationToken)
        => invitations.BusinessGetAsync(request.CompanyId, request.InvitationId, cancellationToken);
}
