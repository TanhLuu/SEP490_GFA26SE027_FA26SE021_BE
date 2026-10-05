using System.Net;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.IntegrationTests;

public sealed class MembershipScenario
{
    public Company Company { get; } = NewCompany("membership-a");
    public Company OtherCompany { get; } = NewCompany("membership-b");
    public Guid Tenant { get; } = Guid.NewGuid();
    public Guid OtherTenant { get; } = Guid.NewGuid();
    public Guid ApplicantId { get; } = Guid.NewGuid();
    public Guid ReviewerId { get; } = Guid.NewGuid();
    public string Owner { get; private set; } = "";
    public string OtherOwner { get; private set; } = "";
    public string Admin { get; private set; } = "";
    public string OtherAdmin { get; private set; } = "";
    public string SuperAdmin { get; private set; } = "";
    public string Custom { get; private set; } = "";
    public string UnitStaff { get; private set; } = "";
    public string Catalog => "/api/association/tenants/" + Tenant;
    public string OtherCatalog => "/api/association/tenants/" + OtherTenant;
    public string Intake => "/api/companies/" + Company.CompanyId + "/membership-applications";
    public string Options => "/api/companies/" + Company.CompanyId + "/associations/" + Tenant + "/membership-options";
    public static string Application(Guid id) => "/api/membership-applications/" + id;
    public string Review(Guid id) => Catalog + "/membership-applications/" + id;
    public async Task SeedAsync(TestDatabase database, BusinessApi api)
    {
        await using var db = database.OpenContext(); db.AddRange(Company, OtherCompany); await db.SaveChangesAsync();
        Owner = api.Iam.Add(ApplicantId, role: "BUSINESS_OWNER", companyId: Company.CompanyId);
        OtherOwner = api.Iam.Add(Guid.NewGuid(), role: "BUSINESS_OWNER", companyId: OtherCompany.CompanyId);
        Admin = api.Iam.Add(ReviewerId, role: "ASSOCIATION_ADMIN", tenantId: Tenant);
        OtherAdmin = api.Iam.Add(Guid.NewGuid(), role: "ASSOCIATION_ADMIN", tenantId: OtherTenant);
        SuperAdmin = api.Iam.Add(Guid.NewGuid(), role: "SUPER_ADMIN");
        Custom = api.Iam.Add(Guid.NewGuid(), role: "ASSOCIATION_STAFF", type: "CUSTOM", tenantId: Tenant);
        UnitStaff = api.Iam.Add(Guid.NewGuid(), role: "UNIT_STAFF", type: "CUSTOM");
    }
    public async Task<MembershipTier> TierAsync(BusinessApi api, string code = "STANDARD", bool otherTenant = false) =>
        await api.PostAsync<MembershipTier>((otherTenant ? OtherCatalog : Catalog) + "/membership-tiers",
            new { code, name = "Descriptive tier", description = "No fee assertion" }, otherTenant ? OtherAdmin : Admin, HttpStatusCode.Created);
    public async Task<MembershipRequirement> RequirementAsync(BusinessApi api, string code, string type, bool required = true, bool otherTenant = false) =>
        await api.PostAsync<MembershipRequirement>((otherTenant ? OtherCatalog : Catalog) + "/membership-requirements",
            new { code, name = code, requirementType = type, isRequired = required, sortOrder = 0 }, otherTenant ? OtherAdmin : Admin, HttpStatusCode.Created);
    public async Task<MembershipApplicationView> CreateAsync(BusinessApi api, Guid? tierId = null, Guid? tenantId = null) =>
        await api.PostAsync<MembershipApplicationView>(Intake, new { tenantId = tenantId ?? Tenant, requestedTierId = tierId }, Owner, HttpStatusCode.Created);
    public async Task<long> VersionAsync(BusinessApi api, Guid id) => (await api.GetAsync<MembershipApplicationView>(Application(id), Owner)).Application.Version;
    private static Company NewCompany(string tax) => new() { CompanyId = Guid.NewGuid(), TaxId = tax, LegalName = "Legal", DisplayName = "Active company",
        Status = CompanyStatus.ACTIVE, VerifiedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
}
