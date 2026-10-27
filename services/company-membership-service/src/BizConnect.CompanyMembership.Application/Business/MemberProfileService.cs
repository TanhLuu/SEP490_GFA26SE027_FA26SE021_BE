using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed record MemberCompany(Guid CompanyId, string DisplayName, string LegalName, string TaxId, string? Description, string? LogoObjectKey,
    string? Email, string? Phone, string? Address, IReadOnlyList<IndustryView> Industries);
public sealed record MemberAccount(string DisplayName, string Email, string? Phone);
public sealed record MemberProfile(MemberCompany Company, IReadOnlyList<MemberAccount> Accounts, ApprovedBusinessRegistration? Registration);

public sealed record MemberPackageTerm(string PackageName, PackageSubscriptionStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, Guid? BillingInvoiceId);

public sealed class MemberProfileService(ICompanyStore store, IBusinessActor actor, ICompanyOwnerLookup owners, IDocumentStorage storage)
{
    private async Task<Membership> MemberAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return await store.FindAsync<Membership>(x => x.TenantId == tenant && x.MembershipId == id, ct)
            ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
    public async Task<MemberProfile> GetAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        var member = await MemberAsync(tenant, id, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == member.CompanyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        var links = await store.ListAsync<CompanyIndustry>(x => x.CompanyId == company.CompanyId, ct);
        var ids = links.Select(x => x.IndustryId).ToArray();
        var industries = await store.ListAsync<Industry>(x => ids.Contains(x.IndustryId), ct);
        var registration = await ApprovedBusinessProfile.ViewAsync(store, company.CompanyId, ct);
        var accounts = await owners.LookupAsync(tenant, [company.CompanyId], ct);
        return new(new(company.CompanyId, company.DisplayName, company.LegalName, company.TaxId, company.Description, company.LogoObjectKey,
            company.Email, company.Phone, company.Address,
            industries.OrderBy(x => x.Name).Select(x => new IndustryView(x.IndustryId, x.Code, x.Name)).ToArray()),
            accounts.Select(x => new MemberAccount(x.DisplayName, x.Email, x.Phone)).ToArray(), registration);
    }
    public async Task<IReadOnlyList<MemberPackageTerm>> PackageHistoryAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        await MemberAsync(tenant, id, ct);
        var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id, ct);
        var ids = terms.Select(x => x.PackageVersionId).Distinct().ToArray();
        var versions = await store.ListAsync<MembershipPackageVersion>(x => ids.Contains(x.PackageVersionId), ct);
        return terms.OrderByDescending(x => x.CreatedAt).Select(x => new MemberPackageTerm(
            versions.Single(v => v.PackageVersionId == x.PackageVersionId).Name, x.Status, x.CreatedAt, x.StartsAt, x.EndsAt, x.BillingInvoiceId)).ToArray();
    }
    public async Task<DocumentDownload> ViewDocumentAsync(Guid tenant, Guid id, Guid documentId, CancellationToken ct)
    {
        var member = await MemberAsync(tenant, id, ct);
        var registration = await ApprovedBusinessProfile.RequireAsync(store, member.CompanyId, ct);
        var document = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == registration.RegistrationId && x.DocumentId == documentId, ct)
            ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        Rules.Require(document.ContentType is "application/pdf" or "image/png" or "image/jpeg", 415, "DOCUMENT_PREVIEW_UNSUPPORTED");
        return await storage.ReadAsync("registration", registration.RegistrationId, document.ObjectKey, document.ChecksumSha256, document.FileName, ct);
    }
}
