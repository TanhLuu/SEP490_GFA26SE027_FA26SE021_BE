using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Industries;
namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed class CompanyProfileActions(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyDirectoryStore directoryStore, ICompanyRepresentativeLookup? representatives = null)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly ICompanyDirectoryStore directoryStore = directoryStore;
    private readonly ICompanyRepresentativeLookup? representatives = representatives;
    public async Task<Company> LoadAsync(Guid id, bool owner, CancellationToken ct, bool read = false)
    {
        if (owner)
            await actor.OwnerAsync(id, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        // A suspended owner may still read the profile and the suspension reason, but not change anything.
        if (owner)
            Rules.Require(company.Status == CompanyStatus.ACTIVE || read && company.Status == CompanyStatus.SUSPENDED, 409, "COMPANY_NOT_ACTIVE");
        return company;
    }

    public Task<T> WriteAsync<T>(Guid companyId, long? version, Func<Task<T>> change, CancellationToken ct, bool industryCatalog = false)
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

        return industryCatalog ? store.SerializedAsync(IndustryCatalogActions.LockId, ApplyAsync, ct) : store.TransactionAsync(ApplyAsync, ct);
    }

    public static T Found<T>(T? entity)
        where T : class => entity ?? throw new BusinessException(404, "PROFILE_RESOURCE_NOT_FOUND");
    public async Task<IReadOnlyList<IndustryView>> IndustryViewsAsync(Guid id, CancellationToken ct)
    {
        var links = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == id, ct);
        var ids = links.Select(x => x.IndustryId).ToArray();
        var industries = await store.ListAsync<Industry>(x => ids.Contains(x.IndustryId), ct);
        return industries.Select(x => new IndustryView(x.IndustryId, x.Code, x.Name)).ToArray();
    }

    public async Task<OwnerProfile> ProjectAsync(Company company, CancellationToken ct) => new(company, await IndustryViewsAsync(company.CompanyId, ct));
    /// <summary>Which public fields are shown, as one comparable history value.</summary>
    public static string PublicSettings(Company c) => string.Join(",", new[] { c.PublicShowDescription ? "DESCRIPTION" : null, c.PublicShowFoundedDate ? "FOUNDED_DATE" : null, c.PublicShowEmail ? "EMAIL" : null, c.PublicShowPhone ? "PHONE" : null, c.PublicShowAddress ? "ADDRESS" : null, c.PublicShowRepresentative ? "REPRESENTATIVE" : null }.Where(x => x is not null));
}
