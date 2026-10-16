using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class CompanyProfileService(ICompanyStore store, IBusinessActor actor, TimeProvider clock)
{
    private async Task<Company> LoadAsync(Guid id, bool owner, CancellationToken ct, bool read = false)
    {
        if (owner) await actor.OwnerAsync(id, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        // A suspended owner may still read the profile and the suspension reason, but not change anything.
        if (owner) Rules.Require(company.Status == CompanyStatus.ACTIVE || read && company.Status == CompanyStatus.SUSPENDED, 409, "COMPANY_NOT_ACTIVE");
        return company;
    }
    private Task<T> WriteAsync<T>(Guid companyId, long? version, Func<Task<T>> change, CancellationToken ct, bool industryCatalog = false)
    {
        async Task<T> ApplyAsync()
        {
            var company = await LoadAsync(companyId, true, ct);
            Rules.Version(company.Version, version);
            var result = await change();
            company.UpdatedAt = clock.GetUtcNow();
            store.Touch(company);
            await store.SaveAsync(ct);
            return result;
        }
        return industryCatalog
            ? store.SerializedAsync(IndustryCatalogService.LockId, ApplyAsync, ct)
            : store.TransactionAsync(ApplyAsync, ct);
    }
    private static T Found<T>(T? entity) where T : class => entity ?? throw new BusinessException(404, "PROFILE_RESOURCE_NOT_FOUND");
    public async Task<OwnerProfile> GetAsync(Guid id, CancellationToken ct) => await ProjectAsync(await LoadAsync(id, true, ct, read: true), ct);
    /// <summary>SA directory of verified companies, whatever their later status (suspended/deactivated stay listed).</summary>
    public async Task<AdminCompanyPage> AdminListAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct); Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        return await store.VerifiedCompaniesAsync(status, search, page, pageSize, ct);
    }
    public async Task<AdminCompanyDetail> AdminGetAsync(Guid id, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == id && x.VerifiedAt != null, ct)
            ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        var registration = (await store.ListAsync<BusinessRegistration>(
                x => x.CompanyId == id && x.Status == BusinessRegistrationStatus.APPROVED, ct))
            .OrderByDescending(x => x.ReviewedAt).FirstOrDefault();
        var memberships = (await store.ListAsync<Membership>(x => x.CompanyId == id, ct))
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new AdminCompanyMembership(x.MembershipId, x.TenantId, x.Status, x.StartsAt, x.EndsAt, x.CreatedAt))
            .ToArray();
        return new(await ProjectAsync(company, ct), registration?.RegistrationId, memberships, company.StatusChangedByAccountId);
    }
    private async Task<IReadOnlyList<IndustryView>> IndustryViewsAsync(Guid id, CancellationToken ct)
    {
        var links = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == id, ct);
        var ids = links.Select(x => x.IndustryId).ToArray();
        var industries = await store.ListAsync<Industry>(x => ids.Contains(x.IndustryId), ct);
        return industries.Select(x => new IndustryView(x.IndustryId, x.Code, x.Name)).ToArray();
    }
    private async Task<OwnerProfile> ProjectAsync(Company company, CancellationToken ct) =>
        new(company, await IndustryViewsAsync(company.CompanyId, ct));
    public async Task<PublicProfile> PublicAsync(Guid id, CancellationToken ct)
    {
        var company = await LoadAsync(id, false, ct);
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 404, "PUBLIC_PROFILE_NOT_FOUND");
        // Public identity only. Contact and legal-account details remain in authorized profiles.
        return new(new(company.CompanyId, company.DisplayName, company.FoundedDate, company.Description, company.LogoObjectKey),
            await IndustryViewsAsync(id, ct));
    }
    public Task<Company> UpdateAsync(Guid id, ProfileInput input, CancellationToken ct) => WriteAsync(id, input.Version, async () =>
    {
        var company = Found(await store.FindAsync<Company>(x => x.CompanyId == id, ct));
        // TaxId and LegalName deliberately have no owner request fields: re-verification is not defined.
        RegistrationService.Apply(company, input);
        return company;
    }, ct);
    public Task<CompanyIndustry> IndustryAsync(Guid companyId, Guid industryId, VersionCommand input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            var industry = Found(await store.FindAsync<Industry>(x => x.IndustryId == industryId, ct));
            var row = await store.FindAsync<CompanyIndustry>(x => x.CompanyId == companyId && x.IndustryId == industryId, ct);
            Rules.Require(row is not null || industry.Status == ActiveStatus.ACTIVE, 409, "INDUSTRY_NOT_ACTIVE");
            if (row is null) { row = new CompanyIndustry { CompanyId = companyId, IndustryId = industryId }; store.Add(row); }
            return row;
        }, ct, industryCatalog: true);
    public Task<bool> UnassignIndustryAsync(Guid companyId, Guid industryId, VersionCommand input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () => { store.Remove(Found(await store.FindAsync<CompanyIndustry>(x => x.CompanyId == companyId && x.IndustryId == industryId, ct))); return true; }, ct);
    public async Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        await actor.ApplicantAsync(ct); Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        return await store.IndustriesAsync(search, page, pageSize, ct);
    }
}
