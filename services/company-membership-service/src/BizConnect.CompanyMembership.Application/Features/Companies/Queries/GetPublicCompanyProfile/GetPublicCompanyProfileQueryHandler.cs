using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPublicCompanyProfile;
public sealed class GetPublicCompanyProfileQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyDirectoryStore directoryStore, MediatR.ISender mediator, ICompanyRepresentativeLookup? representatives = null) : CompanyProfileContext(store, actor, clock, directoryStore, mediator, representatives), IRequestHandler<GetPublicCompanyProfileQuery, PublicProfile>
{
    public async Task<PublicProfile> Handle(GetPublicCompanyProfileQuery request, CancellationToken cancellationToken)
    {
        var id = request.CompanyId;
        var ct = cancellationToken;
        var company = await LoadAsync(id, false, ct);
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 404, "PUBLIC_PROFILE_NOT_FOUND");
        string? representative = null;
        if (company.PublicShowRepresentative && representatives is not null)
        {
            try
            {
                representative = await representatives.NameAsync(id, ct);
            }
            catch (BusinessException error)when (error.Status == 503)
            { /* An unavailable identity service must never expose a guessed or stale name. */
            }
        }

        // Return only the company's explicitly public fields; legal/account data never enters this DTO.
        return new(new(company.CompanyId, company.DisplayName, company.PublicShowFoundedDate ? company.FoundedDate : null, company.PublicShowDescription ? company.Description : null, company.LogoObjectKey, company.PublicShowEmail ? company.Email : null, company.PublicShowPhone ? company.Phone : null, company.PublicShowAddress ? company.Address : null, company.VerifiedAt is not null, representative), await IndustryViewsAsync(id, ct));
    }
}
