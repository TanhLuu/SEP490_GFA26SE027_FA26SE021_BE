using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;

public sealed class GetTenantApplicationQueryHandler(MembershipApplicationService applications) : IRequestHandler<GetTenantApplicationQuery, MembershipApplicationView>
{
    public Task<MembershipApplicationView> Handle(GetTenantApplicationQuery request, CancellationToken cancellationToken)
        => applications.ReviewAsync(request.TenantId, request.ApplicationId, cancellationToken);
}
