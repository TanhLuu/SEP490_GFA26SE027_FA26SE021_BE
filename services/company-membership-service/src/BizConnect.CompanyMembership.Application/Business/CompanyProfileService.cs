using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class CompanyProfileService(ICompanyStore store, IBusinessActor actor, TimeProvider clock)
{
    private async Task<Company> LoadAsync(Guid id, bool owner, CancellationToken ct)
    {
        if (owner) await actor.OwnerAsync(id, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == id, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        if (owner) Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        return company;
    }
    private async Task<T> WriteAsync<T>(Guid companyId, long? version, Func<Task<T>> change, CancellationToken ct) =>
        await store.TransactionAsync(async () =>
        {
            var company = await LoadAsync(companyId, true, ct);
            Rules.Version(company.Version, version);
            var result = await change();
            company.UpdatedAt = clock.GetUtcNow();
            // Child writes share the existing Company concurrency token; no child schema change is needed.
            store.Touch(company);
            await store.SaveAsync(ct);
            return result;
        }, ct);
    private static T Found<T>(T? entity) where T : class => entity ?? throw new BusinessException(404, "PROFILE_RESOURCE_NOT_FOUND");
    private async Task<VisibilityLevel> VisibilityAsync(Guid companyId, VisibilityResourceType type, VisibilityLevel? supplied, CancellationToken ct)
    {
        var policy = await store.FindAsync<CompanyVisibilityPolicy>(x => x.CompanyId == companyId && x.ResourceType == type, ct);
        return Rules.DefaultVisibility(supplied, policy?.VisibilityLevel);
    }
    public async Task<OwnerProfile> GetAsync(Guid id, CancellationToken ct) => await ProjectAsync(await LoadAsync(id, true, ct), ct);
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
        return new(await ProjectAsync(company, ct), registration?.RegistrationId, memberships);
    }
    private async Task<IReadOnlyList<IndustryView>> IndustryViewsAsync(Guid id, CancellationToken ct)
    {
        var links = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == id, ct);
        var ids = links.Select(x => x.IndustryId).ToArray();
        var industries = await store.ListAsync<Industry>(x => ids.Contains(x.IndustryId), ct);
        return industries.Select(x => new IndustryView(x.IndustryId, x.Code, x.Name, links.Single(l => l.IndustryId == x.IndustryId).IsPrimary)).ToArray();
    }
    private async Task<OwnerProfile> ProjectAsync(Company company, CancellationToken ct)
    {
        var id = company.CompanyId;
        return new(company,
            await store.ListAsync<CompanyContact>(x => x.CompanyId == id, ct),
            await store.ListAsync<CompanyRepresentative>(x => x.CompanyId == id, ct),
            await IndustryViewsAsync(id, ct),
            await store.ListAsync<ProductService>(x => x.CompanyId == id, ct),
            await store.ListAsync<CompanyCapability>(x => x.CompanyId == id, ct),
            await store.ListAsync<CompanyMarket>(x => x.CompanyId == id, ct),
            await store.ListAsync<CompanyVisibilityPolicy>(x => x.CompanyId == id, ct));
    }
    public async Task<PublicProfile> PublicAsync(Guid id, CancellationToken ct)
    {
        // One snapshot prevents mixed visibility across concurrent policy/profile changes.
        return await store.TransactionAsync(async () =>
        {
            var company = await LoadAsync(id, false, ct);
            var policy = await store.FindAsync<CompanyVisibilityPolicy>(x => x.CompanyId == id && x.ResourceType == VisibilityResourceType.PROFILE, ct);
            Rules.Require(Rules.Public(company.Status, policy?.VisibilityLevel), 404, "PUBLIC_PROFILE_NOT_FOUND");
            return new PublicProfile(new(company.CompanyId, company.DisplayName, company.FoundedDate, company.WebsiteUrl,
                company.Description, company.LogoObjectKey, company.CompanySize),
                await store.ListAsync<CompanyContact>(x => x.CompanyId == id && x.VisibilityLevel == VisibilityLevel.PUBLIC, ct),
                await IndustryViewsAsync(id, ct),
                await store.ListAsync<ProductService>(x => x.CompanyId == id && x.VisibilityLevel == VisibilityLevel.PUBLIC && x.Status == ProfileItemStatus.ACTIVE, ct),
                await store.ListAsync<CompanyCapability>(x => x.CompanyId == id && x.VisibilityLevel == VisibilityLevel.PUBLIC && x.Status == ProfileItemStatus.ACTIVE, ct),
                await store.ListAsync<CompanyMarket>(x => x.CompanyId == id, ct));
        }, ct);
    }
    public Task<Company> UpdateAsync(Guid id, ProfileInput input, CancellationToken ct) => WriteAsync(id, input.Version, async () =>
    {
        var company = Found(await store.FindAsync<Company>(x => x.CompanyId == id, ct));
        // TaxId and LegalName deliberately have no owner request fields: re-verification is not defined.
        RegistrationService.Apply(company, input);
        return company;
    }, ct);
    public Task<CompanyContact> ContactAsync(Guid companyId, Guid? id, ContactInput input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            var row = id is null ? new CompanyContact { CompanyContactId = Guid.NewGuid(), CompanyId = companyId, CreatedAt = clock.GetUtcNow() }
                : Found(await store.FindAsync<CompanyContact>(x => x.CompanyId == companyId && x.CompanyContactId == id, ct));
            row.ContactType = input.ContactType!.Value; row.Label = input.Label; row.Value = input.Value; row.IsPrimary = input.IsPrimary;
            row.VisibilityLevel = id is null ? await VisibilityAsync(companyId, VisibilityResourceType.CONTACT, input.VisibilityLevel, ct)
                : input.VisibilityLevel ?? row.VisibilityLevel;
            row.UpdatedAt = clock.GetUtcNow(); if (id is null) store.Add(row); return row;
        }, ct);
    public Task<bool> DeleteContactAsync(Guid companyId, Guid id, VersionCommand input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () => { store.Remove(Found(await store.FindAsync<CompanyContact>(x => x.CompanyId == companyId && x.CompanyContactId == id, ct))); return true; }, ct);
    public Task<CompanyRepresentative> RepresentativeAsync(Guid companyId, Guid? id, RepresentativeInput input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            Rules.Require(input.AccountId != Guid.Empty, 400, "INVALID_ACCOUNT_REFERENCE");
            var row = id is null ? new CompanyRepresentative { RepresentativeId = Guid.NewGuid(), CompanyId = companyId, CreatedAt = clock.GetUtcNow() }
                : Found(await store.FindAsync<CompanyRepresentative>(x => x.CompanyId == companyId && x.RepresentativeId == id, ct));
            row.AccountId = input.AccountId; row.FullNameSnapshot = input.FullNameSnapshot; row.PositionTitle = input.PositionTitle;
            row.IsPrimary = input.IsPrimary; row.Status = input.Status!.Value;
            // Profile metadata only: never call IAM to grant any role.
            if (id is null) store.Add(row); return row;
        }, ct);
    public Task<bool> DeleteRepresentativeAsync(Guid companyId, Guid id, VersionCommand input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () => { store.Remove(Found(await store.FindAsync<CompanyRepresentative>(x => x.CompanyId == companyId && x.RepresentativeId == id, ct))); return true; }, ct);
    public Task<CompanyIndustry> IndustryAsync(Guid companyId, Guid industryId, IndustryInput input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            Found(await store.FindAsync<Industry>(x => x.IndustryId == industryId, ct));
            var row = await store.FindAsync<CompanyIndustry>(x => x.CompanyId == companyId && x.IndustryId == industryId, ct);
            if (row is null) { row = new CompanyIndustry { CompanyId = companyId, IndustryId = industryId }; store.Add(row); }
            row.IsPrimary = input.IsPrimary; return row;
        }, ct);
    public Task<bool> UnassignIndustryAsync(Guid companyId, Guid industryId, VersionCommand input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () => { store.Remove(Found(await store.FindAsync<CompanyIndustry>(x => x.CompanyId == companyId && x.IndustryId == industryId, ct))); return true; }, ct);
    public async Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        await actor.ApplicantAsync(ct); Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        return await store.IndustriesAsync(search, page, pageSize, ct);
    }
    public Task<ProductService> ProductAsync(Guid companyId, Guid? id, ProductInput input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            var row = id is null ? new ProductService { ProductServiceId = Guid.NewGuid(), CompanyId = companyId, CreatedAt = clock.GetUtcNow(), Status = ProfileItemStatus.ACTIVE }
                : Found(await store.FindAsync<ProductService>(x => x.CompanyId == companyId && x.ProductServiceId == id, ct));
            row.Name = input.Name; row.Description = input.Description; row.CategoryText = input.CategoryText;
            row.VisibilityLevel = id is null ? await VisibilityAsync(companyId, VisibilityResourceType.PRODUCT_SERVICE, input.VisibilityLevel, ct)
                : input.VisibilityLevel ?? row.VisibilityLevel;
            row.UpdatedAt = clock.GetUtcNow(); if (id is null) store.Add(row); return row;
        }, ct);
    public Task<ProductService> ArchiveProductAsync(Guid companyId, Guid id, VersionCommand input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            var row = Found(await store.FindAsync<ProductService>(x => x.CompanyId == companyId && x.ProductServiceId == id, ct));
            row.Status = ProfileItemStatus.ARCHIVED; row.UpdatedAt = clock.GetUtcNow(); return row;
        }, ct);
    public Task<CompanyCapability> CapabilityAsync(Guid companyId, Guid? id, CapabilityInput input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            var row = id is null ? new CompanyCapability { CapabilityId = Guid.NewGuid(), CompanyId = companyId, CreatedAt = clock.GetUtcNow(), Status = ProfileItemStatus.ACTIVE }
                : Found(await store.FindAsync<CompanyCapability>(x => x.CompanyId == companyId && x.CapabilityId == id, ct));
            row.Name = input.Name; row.Description = input.Description;
            row.VisibilityLevel = id is null ? await VisibilityAsync(companyId, VisibilityResourceType.CAPABILITY, input.VisibilityLevel, ct)
                : input.VisibilityLevel ?? row.VisibilityLevel;
            row.UpdatedAt = clock.GetUtcNow(); if (id is null) store.Add(row); return row;
        }, ct);
    public Task<CompanyCapability> ArchiveCapabilityAsync(Guid companyId, Guid id, VersionCommand input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            var row = Found(await store.FindAsync<CompanyCapability>(x => x.CompanyId == companyId && x.CapabilityId == id, ct));
            row.Status = ProfileItemStatus.ARCHIVED; row.UpdatedAt = clock.GetUtcNow(); return row;
        }, ct);
    public Task<CompanyMarket> MarketAsync(Guid companyId, Guid? id, MarketInput input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            var row = id is null ? new CompanyMarket { CompanyMarketId = Guid.NewGuid(), CompanyId = companyId }
                : Found(await store.FindAsync<CompanyMarket>(x => x.CompanyId == companyId && x.CompanyMarketId == id, ct));
            row.MarketType = input.MarketType!.Value; row.MarketCode = input.MarketCode; row.MarketName = input.MarketName; row.IsPrimary = input.IsPrimary;
            if (id is null) store.Add(row); return row;
        }, ct);
    public Task<bool> DeleteMarketAsync(Guid companyId, Guid id, VersionCommand input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () => { store.Remove(Found(await store.FindAsync<CompanyMarket>(x => x.CompanyId == companyId && x.CompanyMarketId == id, ct))); return true; }, ct);
    public Task<CompanyVisibilityPolicy> VisibilityAsync(Guid companyId, VisibilityResourceType resource, VisibilityInput input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            Rules.Require(Enum.IsDefined(resource), 400, "INVALID_RESOURCE_TYPE");
            var row = await store.FindAsync<CompanyVisibilityPolicy>(x => x.CompanyId == companyId && x.ResourceType == resource, ct);
            if (row is null) { row = new CompanyVisibilityPolicy { VisibilityPolicyId = Guid.NewGuid(), CompanyId = companyId, ResourceType = resource }; store.Add(row); }
            row.VisibilityLevel = input.VisibilityLevel!.Value; row.UpdatedAt = clock.GetUtcNow(); return row;
        }, ct);
    public Task<bool> DeleteVisibilityAsync(Guid companyId, VisibilityResourceType resource, VersionCommand input, CancellationToken ct) =>
        WriteAsync(companyId, input.Version, async () =>
        {
            Rules.Require(Enum.IsDefined(resource), 400, "INVALID_RESOURCE_TYPE");
            store.Remove(Found(await store.FindAsync<CompanyVisibilityPolicy>(x => x.CompanyId == companyId && x.ResourceType == resource, ct))); return true;
        }, ct);
}
