using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;

public sealed class LookupCompaniesQueryHandler(MembershipInvitationService invitations)
    : IRequestHandler<LookupCompaniesQuery, MembershipPage<CompanyLookupItem>>
{
    public Task<MembershipPage<CompanyLookupItem>> Handle(LookupCompaniesQuery request, CancellationToken cancellationToken)
        => invitations.LookupCompaniesAsync(request.TenantId, request.Search, request.PageNumber, request.PageSize, cancellationToken);
}
