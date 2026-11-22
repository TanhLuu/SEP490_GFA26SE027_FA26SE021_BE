using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;
public sealed class GetCompanyProfileQueryHandler(CompanyProfileActions actions, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<GetCompanyProfileQuery, OwnerProfile>
{
    public async Task<OwnerProfile> Handle(GetCompanyProfileQuery request, CancellationToken cancellationToken)
    {
        var id = request.CompanyId;
        var ct = cancellationToken;
        var company = await actions.LoadAsync(id, true, ct, read: true);
        // The dossier remains applicant-scoped, even when a company owner changes later.
        var registration = (await store.ListAsync<BusinessRegistration>(x => x.CompanyId == id && x.ApplicantAccountId == actor.AccountId && x.Status == BusinessRegistrationStatus.APPROVED, ct)).OrderByDescending(x => x.ReviewedAt).ThenByDescending(x => x.RegistrationId).FirstOrDefault();
        return new(company, await actions.IndustryViewsAsync(id, ct), registration?.RegistrationId);
    }
}
