using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;

public sealed class GetPublicCompanyProfileQueryHandler(CompanyProfileService profiles) : IRequestHandler<GetPublicCompanyProfileQuery, PublicProfile>
{
    public Task<PublicProfile> Handle(GetPublicCompanyProfileQuery request, CancellationToken cancellationToken)
        => profiles.PublicAsync(request.CompanyId, cancellationToken);
}
