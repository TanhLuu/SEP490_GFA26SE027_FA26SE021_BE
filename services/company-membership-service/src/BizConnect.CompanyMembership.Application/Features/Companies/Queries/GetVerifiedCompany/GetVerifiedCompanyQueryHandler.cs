using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetVerifiedCompany;
public sealed class GetVerifiedCompanyQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyDirectoryStore directoryStore, MediatR.ISender mediator, ICompanyRepresentativeLookup? representatives = null) : CompanyProfileContext(store, actor, clock, directoryStore, mediator, representatives), IRequestHandler<GetVerifiedCompanyQuery, AdminCompanyDetail>
{
    public async Task<AdminCompanyDetail> Handle(GetVerifiedCompanyQuery request, CancellationToken cancellationToken)
    {
        var id = request.CompanyId;
        var ct = cancellationToken;
        await actor.SuperAdminAsync(ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == id && x.VerifiedAt != null, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        var registration = (await store.ListAsync<BusinessRegistration>(x => x.CompanyId == id && x.Status == BusinessRegistrationStatus.APPROVED, ct)).OrderByDescending(x => x.ReviewedAt).FirstOrDefault();
        var memberships = (await store.ListAsync<Membership>(x => x.CompanyId == id, ct)).OrderByDescending(x => x.CreatedAt).Select(x => new AdminCompanyMembership(x.MembershipId, x.TenantId, x.Status, x.StartsAt, x.EndsAt, x.CreatedAt)).ToArray();
        return new(await ProjectAsync(company, ct), registration?.RegistrationId, memberships, company.StatusChangedByAccountId);
    }
}
