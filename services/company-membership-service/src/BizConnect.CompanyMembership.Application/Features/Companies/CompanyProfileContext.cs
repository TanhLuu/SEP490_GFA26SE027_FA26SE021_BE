using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public abstract class CompanyProfileContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyDirectoryStore directoryStore, MediatR.ISender mediator, ICompanyRepresentativeLookup? representatives = null)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly ICompanyDirectoryStore directoryStore = directoryStore;
    protected readonly MediatR.ISender mediator = mediator;
    protected readonly ICompanyRepresentativeLookup? representatives = representatives;
    protected async Task<Company> LoadAsync(Guid id, bool owner, CancellationToken ct, bool read = false)
    {
        if (owner)
            await actor.OwnerAsync(id, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        // A suspended owner may still read the profile and the suspension reason, but not change anything.
        if (owner)
            Rules.Require(company.Status == CompanyStatus.ACTIVE || read && company.Status == CompanyStatus.SUSPENDED, 409, "COMPANY_NOT_ACTIVE");
        return company;
    }

    protected Task<T> WriteAsync<T>(Guid companyId, long? version, Func<Task<T>> change, CancellationToken ct, bool industryCatalog = false)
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

        return industryCatalog ? store.SerializedAsync(IndustryCatalogContext.LockId, ApplyAsync, ct) : store.TransactionAsync(ApplyAsync, ct);
    }

    protected static T Found<T>(T? entity)
        where T : class => entity ?? throw new BusinessException(404, "PROFILE_RESOURCE_NOT_FOUND");
    protected async Task<IReadOnlyList<IndustryView>> IndustryViewsAsync(Guid id, CancellationToken ct)
    {
        var links = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == id, ct);
        var ids = links.Select(x => x.IndustryId).ToArray();
        var industries = await store.ListAsync<Industry>(x => ids.Contains(x.IndustryId), ct);
        return industries.Select(x => new IndustryView(x.IndustryId, x.Code, x.Name)).ToArray();
    }

    protected async Task<OwnerProfile> ProjectAsync(Company company, CancellationToken ct) => new(company, await IndustryViewsAsync(company.CompanyId, ct));
    /// <summary>Which public fields are shown, as one comparable history value.</summary>
    protected static string PublicSettings(Company c) => string.Join(",", new[] { c.PublicShowDescription ? "DESCRIPTION" : null, c.PublicShowFoundedDate ? "FOUNDED_DATE" : null, c.PublicShowEmail ? "EMAIL" : null, c.PublicShowPhone ? "PHONE" : null, c.PublicShowAddress ? "ADDRESS" : null, c.PublicShowRepresentative ? "REPRESENTATIVE" : null }.Where(x => x is not null));
}
