using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyProfile;
public sealed class GetCompanyProfileQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyDirectoryStore directoryStore, MediatR.ISender mediator, ICompanyRepresentativeLookup? representatives = null) : CompanyProfileContext(store, actor, clock, directoryStore, mediator, representatives), IRequestHandler<GetCompanyProfileQuery, OwnerProfile>
{
    public async Task<OwnerProfile> Handle(GetCompanyProfileQuery request, CancellationToken cancellationToken)
    {
        var id = request.CompanyId;
        var ct = cancellationToken;
        var company = await LoadAsync(id, true, ct, read: true);
        // The dossier remains applicant-scoped, even when a company owner changes later.
        var registration = (await store.ListAsync<BusinessRegistration>(x => x.CompanyId == id && x.ApplicantAccountId == actor.AccountId && x.Status == BusinessRegistrationStatus.APPROVED, ct)).OrderByDescending(x => x.ReviewedAt).ThenByDescending(x => x.RegistrationId).FirstOrDefault();
        return new(company, await IndustryViewsAsync(id, ct), registration?.RegistrationId);
    }
}
