using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;

public sealed class ListCompanyInvitationsQueryHandler(MembershipInvitationService invitations) : IRequestHandler<ListCompanyInvitationsQuery, MembershipPage<MembershipInvitationView>>
{
    public Task<MembershipPage<MembershipInvitationView>> Handle(ListCompanyInvitationsQuery request, CancellationToken cancellationToken)
        => invitations.BusinessListAsync(request.CompanyId, request.Status, request.PageNumber, request.PageSize, cancellationToken);
}
