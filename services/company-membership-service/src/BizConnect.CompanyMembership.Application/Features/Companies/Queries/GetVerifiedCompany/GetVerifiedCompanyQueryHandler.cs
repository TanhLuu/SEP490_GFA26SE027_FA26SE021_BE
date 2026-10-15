using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;

public sealed class GetVerifiedCompanyQueryHandler(CompanyProfileService profiles) : IRequestHandler<GetVerifiedCompanyQuery, AdminCompanyDetail>
{
    public Task<AdminCompanyDetail> Handle(GetVerifiedCompanyQuery request, CancellationToken cancellationToken)
        => profiles.AdminGetAsync(request.CompanyId, cancellationToken);
}
