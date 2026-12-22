using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 11, 3, 3, 0, 0, TimeSpan.Zero);
    public static readonly Guid TenantId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static readonly Guid AccountId = Guid.Parse("00000000-0000-0000-0000-000000000002");
    public static readonly Guid CompanyId = Guid.Parse("00000000-0000-0000-0000-000000000003");

    public static Tenant Tenant(TenantStatus status = TenantStatus.ACTIVE, Guid? id = null)
    {
        var tenant = TenantRules.CreatePending(id ?? TenantId, "HBBA", "Hoa Binh Association", AccountId, Now.AddDays(-10));
        if (status != TenantStatus.PENDING) tenant.StartProvisioning(Now.AddDays(-9));
        if (status is not (TenantStatus.PENDING or TenantStatus.PROVISIONING)) tenant.Activate(Now.AddDays(-8));
        if (status == TenantStatus.SUSPENDED) tenant.Suspend(AccountId, "Legal review", Now.AddDays(-1));
        // CLOSING is only left by the former two-step closing; no rule produces it any more.
        if (status == TenantStatus.CLOSING) tenant.Status = TenantStatus.CLOSING;
        if (status == TenantStatus.CLOSED) { tenant.Suspend(AccountId, "Legal review", Now.AddDays(-1)); tenant.Close(AccountId, "Association dissolved", Now); }
        tenant.Profile = TenantProfileRules.CreateInitial(tenant.TenantId, tenant.LegalName, "HBBA", "office@example.com", "0901234567", "Hoa Binh", Now);
        tenant.Profile.Tenant = tenant;
        return tenant;
    }

    public static PlanVersion Version(decimal price = 100_000m)
    {
        var plan = PlatformPlanRules.Create("STANDARD", "Standard", null, CatalogStatus.ACTIVE, Now.AddDays(-10));
        var version = PlanVersionRules.Create(plan.PlanId, 1, price, BillingPeriod.YEARLY, Now.AddDays(-10), null, Now.AddDays(-10), [], []);
        version.Plan = plan;
        plan.Versions.Add(version);
        return version;
    }

    public static TenantSubscription Term(Tenant tenant, PlanVersion? version = null, bool paid = true)
    {
        version ??= Version();
        var term = TenantSubscriptionRules.CreateInitial(tenant.TenantId, version.PlanVersionId, version.BillingPeriod, Now.AddDays(-5));
        term.PlanVersion = version;
        term.Tenant = tenant;
        tenant.Subscriptions.Add(term);
        if (paid) { term.ConfirmVerifiedPayment(Guid.NewGuid(), Now.AddDays(-5)); term.Activate(Now.AddDays(-5), version.BillingPeriod); }
        return term;
    }

    public static AssociationRegistration Registration(Tenant tenant)
    {
        var registration = AssociationRegistrationStatusRules.CreatePendingAssignment(AccountId, tenant.LegalName, "HBBA", "office@example.com", "0901234567", "Hoa Binh", "An Nguyen", "admin@example.com", null, Now.AddDays(-10));
        registration.EstablishBySuperAdmin(tenant.TenantId, AccountId, Now.AddDays(-9));
        return registration;
    }

    public static readonly byte[] Jpeg = [255, 216, 255, 0];
    public static readonly byte[] SupportImage = [255, 216, 255, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    public static FeatureDefinition Grant(FakeTenantStore state, string code)
    {
        var definition = ImplementedCatalog.Definition.Features.Single(f => f.Code == code);
        var feature = FeatureDefinitionRules.Create(code, definition.Name, definition.Description, CatalogStatus.ACTIVE);
        state.Features.Add(feature);
        var version = state.Row!.Subscriptions[0].PlanVersion;
        version.Features.Add(new PlanVersionFeature { PlanVersionId = version.PlanVersionId, FeatureId = feature.FeatureId, Feature = feature });
        return feature;
    }

    public static QuotaDefinition Limit(FakeTenantStore state, string code, decimal value)
    {
        var definition = ImplementedCatalog.Definition.Quotas.Single(q => q.Code == code);
        var quota = QuotaDefinitionRules.Create(code, definition.Name, definition.Unit, definition.Description);
        var version = state.Row!.Subscriptions[0].PlanVersion;
        version.Quotas.Add(new PlanVersionQuota { PlanVersionId = version.PlanVersionId, QuotaId = quota.QuotaId, Quota = quota, LimitValue = value });
        return quota;
    }

    public static async Task SeedLogo(Tenant tenant, FakePrivateFiles files)
    {
        var stored = await files.PutAsync("tenant-logo", tenant.TenantId, Guid.NewGuid(), Jpeg, default);
        tenant.Branding = TenantBrandingRules.Create(tenant.TenantId, null, null, "#184534", "#BC8B42", Now);
        tenant.Branding.SetImage(false, stored.ObjectKey, "image/jpeg", stored.ChecksumSha256, stored.Size, Now);
        tenant.Branding.Tenant = tenant;
    }
}
