using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;

public sealed class GetCompanyProfileQueryHandler(CompanyProfileService profiles) : IRequestHandler<GetCompanyProfileQuery, OwnerProfile>
{
    public Task<OwnerProfile> Handle(GetCompanyProfileQuery request, CancellationToken cancellationToken)
        => profiles.GetAsync(request.CompanyId, cancellationToken);
}
