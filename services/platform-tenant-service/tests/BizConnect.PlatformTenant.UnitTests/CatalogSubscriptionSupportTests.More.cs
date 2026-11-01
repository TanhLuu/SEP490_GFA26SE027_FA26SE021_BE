using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

/// <summary>Additional FN-015/FN-016 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class CatalogSubscriptionSupportTests
{
    // FN-015-01
    [Fact, UnitCase("FN-015-01", "UTCID05", "N", Pre = "SA creates a plan", Input = "code empty; name='Goi moi'",
        Return = "Plan created with generated code PLAN_...")]
    public async Task FN015_01_UTCID05_CreatePlan_GeneratedCode()
        => Assert.StartsWith("PLAN_", (await Catalog().CreatePlanAsync(new CreatePlatformPlanRequest("", "Goi moi", null, CatalogStatus.ACTIVE), default)).Code);

    [Fact, UnitCase("FN-015-01", "UTCID06", "A", Pre = "SA creates a plan", Input = "name='   '",
        Return = "No plan", Exception = "DomainValidationException")]
    public async Task FN015_01_UTCID06_CreatePlan_BlankName_Rejected()
        => await Assert.ThrowsAsync<DomainValidationException>(() => Catalog().CreatePlanAsync(new CreatePlatformPlanRequest("PRO", "   ", null, CatalogStatus.ACTIVE), default));

    [Fact, UnitCase("FN-015-01", "UTCID07", "B", Pre = "Plan name max 150 chars", Input = "name of 151 characters",
        Return = "No plan", Exception = "DomainValidationException")]
    public async Task FN015_01_UTCID07_CreatePlan_NameTooLong_Rejected()
        => await Assert.ThrowsAsync<DomainValidationException>(() => Catalog().CreatePlanAsync(new CreatePlatformPlanRequest("PRO", new string('n', 151), null, CatalogStatus.ACTIVE), default));

    [Fact, UnitCase("FN-015-01", "UTCID08", "B", Pre = "Plan code max 80 chars", Input = "code of 81 characters",
        Return = "No plan", Exception = "DomainValidationException")]
    public async Task FN015_01_UTCID08_CreatePlan_CodeTooLong_Rejected()
        => await Assert.ThrowsAsync<DomainValidationException>(() => Catalog().CreatePlanAsync(new CreatePlatformPlanRequest(new string('C', 81), "Goi", null, CatalogStatus.ACTIVE), default));

    [Fact, UnitCase("FN-015-01", "UTCID09", "A", Pre = "SA creates a plan", Input = "status value 9 (undefined)",
        Return = "No plan", Exception = "DomainValidationException")]
    public async Task FN015_01_UTCID09_CreatePlan_UnknownStatus_Rejected()
        => await Assert.ThrowsAsync<DomainValidationException>(() => Catalog().CreatePlanAsync(new CreatePlatformPlanRequest("PRO", "Goi", null, (CatalogStatus)9), default));

    [Fact, UnitCase("FN-015-01", "UTCID10", "A", Pre = "Plan BASIC ACTIVE", Input = "update name='   '",
        Return = "Name unchanged", Exception = "DomainValidationException")]
    public async Task FN015_01_UTCID10_UpdatePlan_BlankName_Rejected()
    {
        var plan = SeedPlan();
        await Assert.ThrowsAsync<DomainValidationException>(() => Catalog().UpdatePlanAsync(plan.PlanId, new UpdatePlatformPlanRequest("   ", null, CatalogStatus.ACTIVE), default));
        Assert.Equal("Goi co ban", plan.Name);
    }

    [Fact, UnitCase("FN-015-01", "UTCID11", "N", Pre = "Plan BASIC without description", Input = "update description='Danh cho hiep hoi nho'",
        Return = "Description saved; code unchanged")]
    public async Task FN015_01_UTCID11_UpdatePlan_Description()
    {
        var plan = SeedPlan();
        var view = await Catalog().UpdatePlanAsync(plan.PlanId, new UpdatePlatformPlanRequest("Goi co ban", "Danh cho hiep hoi nho", CatalogStatus.ACTIVE), default);
        Assert.Equal("Danh cho hiep hoi nho", view.Description);
        Assert.Equal("BASIC", view.Code);
    }

    // FN-015-02
    private async Task<string?> VersionError(Func<CreatePlanVersionRequest, CreatePlanVersionRequest> change)
    {
        var (plan, feature, quota) = Configured();
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, change(Version(feature.FeatureId, quota.QuotaId)), default));
        return ex.GetType().Name;
    }

    [Fact, UnitCase("FN-015-02", "UTCID08", "A", Pre = "Plan configured", Input = "Features=null",
        Return = "No version", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID08_NullFeatures_Rejected()
        => Assert.Equal(nameof(ApplicationValidationException), await VersionError(r => r with { Features = null! }));

    [Fact, UnitCase("FN-015-02", "UTCID09", "A", Pre = "Plan configured", Input = "BillingPeriod missing",
        Return = "No version", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID09_NoBillingPeriod_Rejected()
        => Assert.Equal(nameof(ApplicationValidationException), await VersionError(r => r with { BillingPeriod = null }));

    [Fact, UnitCase("FN-015-02", "UTCID10", "B", Pre = "Plan configured", Input = "VersionNo=-1",
        Return = "No version", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID10_NegativeVersionNo_Rejected()
        => Assert.Equal(nameof(ApplicationValidationException), await VersionError(r => r with { VersionNo = -1 }));

    [Fact, UnitCase("FN-015-02", "UTCID11", "A", Pre = "Plan configured", Input = "quota limit=1.5 (not whole)",
        Return = "No version", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID11_FractionalLimit_Rejected()
    {
        var (plan, feature, quota) = Configured();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId, limit: 1.5m), default));
    }

    [Fact, UnitCase("FN-015-02", "UTCID12", "A", Pre = "Plan configured", Input = "price=1000.5 (not whole VND)",
        Return = "No version", Exception = "ApplicationValidationException PLAN_PRICE_OUT_OF_RANGE")]
    public async Task FN015_02_UTCID12_FractionalPrice_Rejected()
    {
        var (plan, feature, quota) = Configured();
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId, price: 1000.5m), default));
        Assert.Equal("PLAN_PRICE_OUT_OF_RANGE", ex.Code);
    }

    [Fact, UnitCase("FN-015-02", "UTCID13", "B", Pre = "Price max 50,000,000 VND", Input = "price=50,000,001",
        Return = "No version", Exception = "ApplicationValidationException PLAN_PRICE_OUT_OF_RANGE")]
    public async Task FN015_02_UTCID13_PriceAboveMaximum_Rejected()
    {
        var (plan, feature, quota) = Configured();
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId, price: 50_000_001m), default));
        Assert.Equal("PLAN_PRICE_OUT_OF_RANGE", ex.Code);
    }

    [Fact, UnitCase("FN-015-02", "UTCID14", "B", Pre = "Price min 1,000 VND", Input = "price=1,000",
        Return = "Version created")]
    public async Task FN015_02_UTCID14_PriceAtMinimum_Accepted()
    {
        var (plan, feature, quota) = Configured();
        Assert.Equal(1000m, (await Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId, price: 1000m), default)).PriceAmount);
    }

    [Fact, UnitCase("FN-015-02", "UTCID15", "A", Pre = "Plan id unknown", Input = "create version",
        Return = "No version", Exception = "NotFoundException")]
    public async Task FN015_02_UTCID15_UnknownPlan_NotFound()
    {
        var (_, feature, quota) = Configured();
        await Assert.ThrowsAsync<NotFoundException>(() => Catalog().CreatePlanVersionAsync(Guid.NewGuid(), Version(feature.FeatureId, quota.QuotaId), default));
    }

    [Fact, UnitCase("FN-015-02", "UTCID16", "A", Pre = "Plan configured", Input = "feature id not in catalog",
        Return = "No version", Exception = "NotFoundException")]
    public async Task FN015_02_UTCID16_UnknownFeature_NotFound()
    {
        var (plan, _, quota) = Configured();
        await Assert.ThrowsAsync<NotFoundException>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, Version(Guid.NewGuid(), quota.QuotaId), default));
    }

    [Fact, UnitCase("FN-015-02", "UTCID17", "A", Pre = "Feature EVENT_CREATION is INACTIVE", Input = "version with EVENT_CREATION and EVENTS_PER_MONTH",
        Return = "No version", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID17_InactiveFeature_Rejected()
    {
        var plan = SeedPlan();
        var feature = FeatureDefinition.Create("EVENT_CREATION", "Tao su kien", null, CatalogStatus.INACTIVE);
        var quota = QuotaDefinition.Create("EVENTS_PER_MONTH", "Su kien moi thang", "sự kiện/tháng", null);
        _catalog.Features.Add(feature);
        _catalog.Quotas.Add(quota);
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId), default));
    }

    [Fact, UnitCase("FN-015-02", "UTCID18", "A", Pre = "Catalog contains legacy feature LEGACY_FLAG", Input = "version with LEGACY_FLAG",
        Return = "No version", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID18_UnimplementedFeature_Rejected()
    {
        var (plan, _, quota) = Configured();
        var legacy = FeatureDefinition.Create("LEGACY_FLAG", "Co cu", null, CatalogStatus.ACTIVE);
        _catalog.Features.Add(legacy);
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, Version(legacy.FeatureId, quota.QuotaId), default));
    }

    [Fact, UnitCase("FN-015-02", "UTCID19", "A", Pre = "Quota EVENTS_PER_MONTH belongs to EVENT_CREATION", Input = "version with MEMBERSHIP_ACTIVATION + EVENTS_PER_MONTH",
        Return = "No version", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID19_QuotaOfUnselectedFeature_Rejected()
    {
        var (plan, feature, _) = Configured();
        var events = QuotaDefinition.Create("EVENTS_PER_MONTH", "Su kien moi thang", "sự kiện/tháng", null);
        _catalog.Quotas.Add(events);
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, events.QuotaId), default));
    }

    [Fact, UnitCase("FN-015-02", "UTCID20", "A", Pre = "Version dates", Input = "same feature listed twice",
        Return = "No version", Exception = "DomainValidationException")]
    public void FN015_02_UTCID20_DuplicateFeature_Rejected()
    {
        var feature = Guid.NewGuid();
        Assert.Throws<DomainValidationException>(() => PlanVersion.Create(Guid.NewGuid(), 1, 1_000_000m, BillingPeriod.YEARLY, T0, T0.AddYears(1), T0, [feature, feature], []));
    }

    [Fact, UnitCase("FN-015-02", "UTCID21", "A", Pre = "Version dates", Input = "same quota listed twice",
        Return = "No version", Exception = "DomainValidationException")]
    public void FN015_02_UTCID21_DuplicateQuota_Rejected()
    {
        var quota = Guid.NewGuid();
        Assert.Throws<DomainValidationException>(() => PlanVersion.Create(Guid.NewGuid(), 1, 1_000_000m, BillingPeriod.YEARLY, T0, T0.AddYears(1), T0, [], [(quota, 10m), (quota, 20m)]));
    }

    [Fact, UnitCase("FN-015-02", "UTCID22", "N", Pre = "Plan already has version 1", Input = "create second version with VersionNo omitted",
        Return = "Version number 2 assigned automatically")]
    public async Task FN015_02_UTCID22_SecondVersion_AutoNumbered()
    {
        var (plan, feature, quota) = Configured();
        var service = Catalog();
        await service.CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId), default);
        Assert.Equal(2, (await service.CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId, price: 2_000_000m), default)).VersionNo);
    }

    [Fact, UnitCase("FN-015-02", "UTCID23", "N", Pre = "Plan configured", Input = "VersionNo=5 given explicitly",
        Return = "Version number 5")]
    public async Task FN015_02_UTCID23_ExplicitVersionNo()
    {
        var (plan, feature, quota) = Configured();
        Assert.Equal(5, (await Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId) with { VersionNo = 5 }, default)).VersionNo);
    }

    [Fact, UnitCase("FN-015-02", "UTCID24", "B", Pre = "Plan configured", Input = "ACTIVE_MEMBERS limit=0",
        Return = "Version created (zero permits no extra usage)")]
    public async Task FN015_02_UTCID24_ZeroLimit_Accepted()
    {
        var (plan, feature, quota) = Configured();
        Assert.Equal(1, (await Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId, limit: 0), default)).VersionNo);
    }

    [Fact, UnitCase("FN-015-02", "UTCID25", "A", Pre = "Version for a plan", Input = "planId=Guid.Empty",
        Return = "No version", Exception = "DomainValidationException")]
    public void FN015_02_UTCID25_EmptyPlanId_Rejected()
        => Assert.Throws<DomainValidationException>(() => PlanVersion.Create(Guid.Empty, 1, 1_000_000m, BillingPeriod.YEARLY, T0, T0.AddYears(1), T0, [], []));

    [Fact, UnitCase("FN-015-02", "UTCID26", "B", Pre = "AI reserved slots allowed 0–16; priority weight 1–10", Input = "AI_RESERVED_SLOTS=17; AI_PRIORITY_WEIGHT=0",
        Return = "Both rejected", Exception = "ApplicationValidationException PLAN_AI_CAPACITY_OUT_OF_RANGE")]
    public void FN015_02_UTCID26_AiSlotAndWeightBoundaries()
    {
        Assert.Equal("PLAN_AI_CAPACITY_OUT_OF_RANGE", Assert.Throws<ApplicationValidationException>(() => ImplementedCatalog.ValidateAiLimit(ImplementedCatalog.AiReservedSlots, 17)).Code);
        Assert.Equal("PLAN_AI_CAPACITY_OUT_OF_RANGE", Assert.Throws<ApplicationValidationException>(() => ImplementedCatalog.ValidateAiLimit(ImplementedCatalog.AiPriorityWeight, 0)).Code);
    }

    [Fact, UnitCase("FN-015-02", "UTCID27", "N", Pre = "Version dates", Input = "effectiveTo=null (open-ended)",
        Return = "Version created without end date")]
    public void FN015_02_UTCID27_OpenEndedVersion()
        => Assert.Null(PlanVersion.Create(Guid.NewGuid(), 1, 1_000_000m, BillingPeriod.MONTHLY, T0, null, T0, [], []).EffectiveTo);

    // FN-015-03
    [Fact, UnitCase("FN-015-03", "UTCID06", "A", Pre = "Feature MEMBERSHIP_ACTIVATION exists", Input = "create feature MEMBERSHIP_ACTIVATION",
        Return = "No duplicate", Exception = "ConflictException")]
    public async Task FN015_03_UTCID06_DuplicateFeature_Conflict()
    {
        Configured();
        await Assert.ThrowsAsync<ConflictException>(() => Catalog().CreateFeatureAsync(new CreateFeatureDefinitionRequest("MEMBERSHIP_ACTIVATION", "x", null, CatalogStatus.ACTIVE), default));
    }

    [Fact, UnitCase("FN-015-03", "UTCID07", "A", Pre = "Feature id unknown", Input = "update feature",
        Return = "Nothing changed", Exception = "NotFoundException")]
    public async Task FN015_03_UTCID07_UpdateUnknownFeature_NotFound()
        => await Assert.ThrowsAsync<NotFoundException>(() => Catalog().UpdateFeatureAsync(Guid.NewGuid(), new UpdateFeatureDefinitionRequest("x", null, CatalogStatus.ACTIVE), default));

    [Fact, UnitCase("FN-015-03", "UTCID08", "N", Pre = "Non-core feature EVENT_CREATION ACTIVE", Input = "update status=INACTIVE",
        Return = "Status INACTIVE")]
    public async Task FN015_03_UTCID08_DeactivateOptionalFeature()
    {
        var feature = FeatureDefinition.Create("EVENT_CREATION", "Tao su kien", null, CatalogStatus.ACTIVE);
        _catalog.Features.Add(feature);
        Assert.Equal(CatalogStatus.INACTIVE, (await Catalog().UpdateFeatureAsync(feature.FeatureId, new UpdateFeatureDefinitionRequest("Tao su kien", null, CatalogStatus.INACTIVE), default)).Status);
    }

    [Fact, UnitCase("FN-015-03", "UTCID09", "A", Pre = "Only implemented quotas allowed", Input = "create quota code=PARKING_SLOTS",
        Return = "No quota", Exception = "ApplicationValidationException")]
    public async Task FN015_03_UTCID09_UnknownQuota_Rejected()
        => await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreateQuotaAsync(new CreateQuotaDefinitionRequest("PARKING_SLOTS", "x", "x", null), default));

    [Fact, UnitCase("FN-015-03", "UTCID10", "B", Pre = "Feature name max 150 chars", Input = "create EVENT_CREATION with name of 151 characters",
        Return = "No feature", Exception = "DomainValidationException")]
    public async Task FN015_03_UTCID10_FeatureNameTooLong_Rejected()
        => await Assert.ThrowsAsync<DomainValidationException>(() => Catalog().CreateFeatureAsync(new CreateFeatureDefinitionRequest("EVENT_CREATION", new string('n', 151), null, CatalogStatus.ACTIVE), default));

    [Fact, UnitCase("FN-015-03", "UTCID11", "A", Pre = "Core feature MEMBERSHIP_ACTIVATION", Input = "rename to 'Kich hoat' keeping ACTIVE",
        Return = "Name updated (core feature may be renamed)")]
    public async Task FN015_03_UTCID11_RenameCoreFeature_Allowed()
    {
        var (_, feature, _) = Configured();
        Assert.Equal("Kich hoat", (await Catalog().UpdateFeatureAsync(feature.FeatureId, new UpdateFeatureDefinitionRequest("Kich hoat", null, CatalogStatus.ACTIVE), default)).Name);
    }

    // FN-016-01
    [Fact, UnitCase("FN-016-01", "UTCID05", "B", Pre = "ACTIVE monthly term from T0", Input = "IsCurrentAt(T0) and IsCurrentAt(T0-1s)",
        Return = "true at StartsAt; false 1 second before")]
    public void FN016_01_UTCID05_StartBoundary()
    {
        var sub = ActiveMonthly();
        Assert.True(sub.IsCurrentAt(T0));
        Assert.False(sub.IsCurrentAt(T0.AddSeconds(-1)));
    }

    [Fact, UnitCase("FN-016-01", "UTCID06", "N", Pre = "AA with TENANT_SUBSCRIPTION_READ", Input = "get current subscription",
        Return = "Repository asked for the current term")]
    public async Task FN016_01_UTCID06_ReadCurrent()
    {
        var (service, repo, tenant) = Manage();
        await service.GetCurrentAsync(tenant, default);
        Assert.Equal(["current"], repo.Calls);
    }

    [Fact, UnitCase("FN-016-01", "UTCID07", "B", Pre = "AA with read permission", Input = "subscription history page=0",
        Return = "No data", Exception = "ApplicationValidationException")]
    public async Task FN016_01_UTCID07_HistoryPageZero_Rejected()
    {
        var (service, repo, tenant) = Manage();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.GetPageAsync(tenant, 0, 20, default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-016-01", "UTCID08", "B", Pre = "AA with read permission", Input = "subscription history pageSize=101",
        Return = "No data", Exception = "ApplicationValidationException")]
    public async Task FN016_01_UTCID08_HistoryPageSizeOverLimit_Rejected()
    {
        var (service, _, tenant) = Manage();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.GetPageAsync(tenant, 1, 101, default));
    }

    [Fact, UnitCase("FN-016-01", "UTCID09", "B", Pre = "AA with read permission", Input = "subscription history page=1; pageSize=100",
        Return = "Repository asked for the page")]
    public async Task FN016_01_UTCID09_HistoryMaximumPageSize()
    {
        var (service, repo, tenant) = Manage();
        await service.GetPageAsync(tenant, 1, 100, default);
        Assert.Equal(["page"], repo.Calls);
    }

    [Fact, UnitCase("FN-016-01", "UTCID10", "A", Pre = "Monthly term ended early (CANCELLED)", Input = "IsCurrentAt(T0 + 1 day)",
        Return = "false")]
    public void FN016_01_UTCID10_CancelledNotCurrent()
    {
        var sub = ActiveMonthly();
        sub.EndForReplacement(T0.AddHours(1));
        Assert.False(sub.IsCurrentAt(T0.AddDays(1)));
    }

    [Fact, UnitCase("FN-016-01", "UTCID11", "A", Pre = "Staff of another association", Input = "get current subscription of T1",
        Return = "Repository not called", Exception = "ForbiddenException")]
    public async Task FN016_01_UTCID11_OtherTenant_Forbidden()
    {
        var repo = new RecordingSubscriptions();
        var service = new SubscriptionService(repo, new TenantAccessAuthorizer(TestAccount.Association(Guid.NewGuid(), TenantPermissions.SubscriptionRead)), new FixedClock());
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetCurrentAsync(Guid.NewGuid(), default));
        Assert.Empty(repo.Calls);
    }

    // FN-016-02
    [Fact, UnitCase("FN-016-02", "UTCID06", "A", Pre = "AA with manage permission", Input = "targetPlanVersionId=Guid.Empty",
        Return = "Repository not called", Exception = "ApplicationValidationException")]
    public async Task FN016_02_UTCID06_EmptyTarget_Rejected()
    {
        var (service, repo, tenant) = Manage();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.CreateNextAsync(tenant, Guid.Empty, SubscriptionOperation.RENEW, default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-016-02", "UTCID07", "A", Pre = "Future term", Input = "CreateNext(INITIAL)",
        Return = "No term", Exception = "DomainValidationException")]
    public void FN016_02_UTCID07_NextWithInitialOperation_Rejected()
        => Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0, T0, SubscriptionOperation.INITIAL));

    [Fact, UnitCase("FN-016-02", "UTCID08", "B", Pre = "Future term", Input = "CreateNext starting 1 second before creation",
        Return = "No term", Exception = "DomainValidationException")]
    public void FN016_02_UTCID08_NextStartingBeforeCreation_Rejected()
        => Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0.AddSeconds(-1), T0, SubscriptionOperation.RENEW));

    // FN-016-03
    [Fact, UnitCase("FN-016-03", "UTCID07", "N", Pre = "Term PENDING_PAYMENT, never paid", Input = "CancelUnpaidPurchase()",
        Return = "Status CANCELLED; CancelledAt=T0")]
    public void FN016_03_UTCID07_CancelUnpaid()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0);
        Assert.True(sub.CancelUnpaidPurchase(T0));
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, sub.Status);
        Assert.Equal(T0, sub.CancelledAt);
    }

    [Fact, UnitCase("FN-016-03", "UTCID08", "B", Pre = "Unpaid term already CANCELLED", Input = "CancelUnpaidPurchase() again",
        Return = "false (idempotent)")]
    public void FN016_03_UTCID08_CancelUnpaidTwice_Idempotent()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0);
        sub.CancelUnpaidPurchase(T0);
        Assert.False(sub.CancelUnpaidPurchase(T0.AddMinutes(1)));
    }

    [Fact, UnitCase("FN-016-03", "UTCID09", "A", Pre = "CHANGE_PLAN term without verified invoice", Input = "ActivatePaidReplacement()",
        Return = "Status PENDING_PAYMENT", Exception = "DomainValidationException")]
    public void FN016_03_UTCID09_ReplacementWithoutPayment_Rejected()
    {
        var replacement = TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0, T0, SubscriptionOperation.CHANGE_PLAN);
        Assert.Throws<DomainValidationException>(() => replacement.ActivatePaidReplacement(T0, BillingPeriod.YEARLY));
    }

    [Fact, UnitCase("FN-016-03", "UTCID10", "A", Pre = "Paid INITIAL term", Input = "ActivatePaidReplacement()",
        Return = "Not activated as replacement", Exception = "DomainValidationException")]
    public void FN016_03_UTCID10_ReplacementOnInitialTerm_Rejected()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        Assert.Throws<DomainValidationException>(() => sub.ActivatePaidReplacement(T0, BillingPeriod.YEARLY));
    }

    [Fact, UnitCase("FN-016-03", "UTCID11", "B", Pre = "Paid RENEW term already ACTIVE", Input = "ActivatePaidReplacement() again",
        Return = "false; term unchanged")]
    public void FN016_03_UTCID11_ReplacementTwice_Idempotent()
    {
        var renew = TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0, T0, SubscriptionOperation.RENEW);
        renew.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        renew.ActivatePaidReplacement(T0, BillingPeriod.MONTHLY);
        Assert.False(renew.ActivatePaidReplacement(T0.AddDays(1), BillingPeriod.MONTHLY));
    }

    [Fact, UnitCase("FN-016-03", "UTCID12", "A", Pre = "Term not yet active", Input = "EndForReplacement()",
        Return = "Status unchanged", Exception = "DomainValidationException")]
    public void FN016_03_UTCID12_EndInactiveTerm_Rejected()
        => Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0).EndForReplacement(T0));

    [Fact, UnitCase("FN-016-03", "UTCID13", "B", Pre = "ACTIVE monthly term", Input = "EndForReplacement exactly at EndsAt",
        Return = "Rejected (term already over)", Exception = "DomainValidationException")]
    public void FN016_03_UTCID13_EndAtTermEnd_Rejected()
    {
        var sub = ActiveMonthly();
        Assert.Throws<DomainValidationException>(() => sub.EndForReplacement(sub.EndsAt));
    }

    [Fact, UnitCase("FN-016-03", "UTCID14", "N", Pre = "AA with manage permission", Input = "activate paid term now; acceptRemainingTimeLoss=true",
        Return = "Repository asked to activate now")]
    public async Task FN016_03_UTCID14_ActivateNowWithConsent()
    {
        var (service, repo, tenant) = Manage();
        await service.ActivateNowAsync(tenant, Guid.NewGuid(), new ActivateSubscriptionNowRequest { AcceptRemainingTimeLoss = true }, default);
        Assert.Equal(["activateNow"], repo.Calls);
    }

    [Fact, UnitCase("FN-016-03", "UTCID15", "A", Pre = "Staff with read permission only", Input = "activate paid term now with consent",
        Return = "Repository not called", Exception = "ForbiddenException")]
    public async Task FN016_03_UTCID15_ActivateNowWithoutManagePermission_Forbidden()
    {
        var tenant = Guid.NewGuid();
        var repo = new RecordingSubscriptions();
        var service = new SubscriptionService(repo, new TenantAccessAuthorizer(TestAccount.Association(tenant, TenantPermissions.SubscriptionRead)), new FixedClock());
        await Assert.ThrowsAsync<ForbiddenException>(() => service.ActivateNowAsync(tenant, Guid.NewGuid(), new ActivateSubscriptionNowRequest { AcceptRemainingTimeLoss = true }, default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-016-03", "UTCID16", "N", Pre = "Old term ACTIVE; paid replacement starts now", Input = "EndForReplacement(T0+1h)",
        Return = "Old term CANCELLED with CancelledAt=T0+1h; purchased EndsAt kept")]
    public void FN016_03_UTCID16_EndForReplacement_KeepsPeriod()
    {
        var sub = ActiveMonthly();
        var ends = sub.EndsAt;
        sub.EndForReplacement(T0.AddHours(1));
        Assert.Equal(T0.AddHours(1), sub.CancelledAt);
        Assert.Equal(ends, sub.EndsAt);
    }

    [Fact, UnitCase("FN-016-03", "UTCID17", "A", Pre = "Paid term (invoice bound)", Input = "ConfirmVerifiedPayment on CANCELLED unpaid term",
        Return = "Not confirmed", Exception = "DomainValidationException")]
    public void FN016_03_UTCID17_ConfirmCancelledTerm_Rejected()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0);
        sub.CancelUnpaidPurchase(T0);
        Assert.Throws<DomainValidationException>(() => sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0));
    }

    [Fact, UnitCase("FN-016-03", "UTCID18", "B", Pre = "Paid CHANGE_PLAN term", Input = "ActivatePaidReplacement(T0, MONTHLY)",
        Return = "ACTIVE from T0 for one month")]
    public void FN016_03_UTCID18_ReplacementStartsNow()
    {
        var replacement = TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0.AddDays(5), T0, SubscriptionOperation.CHANGE_PLAN);
        replacement.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        replacement.ActivatePaidReplacement(T0, BillingPeriod.MONTHLY);
        Assert.Equal(T0, replacement.StartsAt);
        Assert.Equal(TenantSubscription.CalculateEndsAt(T0, BillingPeriod.MONTHLY), replacement.EndsAt);
    }

    [Fact, UnitCase("FN-016-03", "UTCID19", "A", Pre = "AA with manage permission", Input = "reconcile without synchronization service; empty subscription id",
        Return = "No change", Exception = "ServiceUnavailableException")]
    public async Task FN016_03_UTCID19_ReconcileEmptyId_Unavailable()
    {
        var (service, _, tenant) = Manage();
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => service.ReconcileAsync(tenant, Guid.Empty, default));
    }
    // FN-016-01 (more)
    [Fact, UnitCase("FN-016-01", "UTCID12", "A", Pre = "RENEW term PENDING_PAYMENT inside its planned period", Input = "IsCurrentAt(start + 1 day)",
        Return = "false (unpaid renewal is not current)")]
    public void FN016_01_UTCID12_UnpaidRenewalNotCurrent()
        => Assert.False(TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0, T0, SubscriptionOperation.RENEW).IsCurrentAt(T0.AddDays(1)));

    [Fact, UnitCase("FN-016-01", "UTCID13", "N", Pre = "ACTIVE yearly term from T0", Input = "IsCurrentAt(T0 + 200 days)",
        Return = "true")]
    public void FN016_01_UTCID13_YearlyMidTerm()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        sub.Activate(T0, BillingPeriod.YEARLY);
        Assert.True(sub.IsCurrentAt(T0.AddDays(200)));
    }

    [Fact, UnitCase("FN-016-01", "UTCID14", "B", Pre = "AA with read permission", Input = "subscription history pageSize=0",
        Return = "No data", Exception = "ApplicationValidationException")]
    public async Task FN016_01_UTCID14_HistoryPageSizeZero_Rejected()
    {
        var (service, repo, tenant) = Manage();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.GetPageAsync(tenant, 1, 0, default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-016-01", "UTCID15", "A", Pre = "Staff without TENANT_SUBSCRIPTION_READ", Input = "subscription history page=1",
        Return = "Repository not called", Exception = "ForbiddenException")]
    public async Task FN016_01_UTCID15_HistoryWithoutPermission_Forbidden()
    {
        var tenant = Guid.NewGuid();
        var repo = new RecordingSubscriptions();
        var service = new SubscriptionService(repo, new TenantAccessAuthorizer(TestAccount.Association(tenant)), new FixedClock());
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetPageAsync(tenant, 1, 20, default));
        Assert.Empty(repo.Calls);
    }

    // FN-018-02 (more)
    [Fact, UnitCase("FN-018-02", "UTCID05", "B", Pre = "AA of T1", Input = "messages page=0",
        Return = "No data", Exception = "ApplicationValidationException")]
    public async Task FN018_02_UTCID05_MessagePageZero_Rejected()
    {
        var (service, request, tenant) = Inbox();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.MessagesAsync(tenant, request.SupportRequestId, 0, 20, default));
    }

    // FN-018-03 (more)
    [Fact, UnitCase("FN-018-03", "UTCID06", "A", Pre = "Request RESOLVED", Input = "receiver replies without reopening",
        Return = "Status RESOLVED", Exception = "DomainValidationException")]
    public void FN018_03_UTCID06_ReplyToResolved_Rejected()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "x", T0);
        request.Reply(receiver: true);
        request.Resolve(T0, "Da xu ly");
        Assert.Throws<DomainValidationException>(() => request.Reply(receiver: true));
    }

    [Fact, UnitCase("FN-018-03", "UTCID07", "N", Pre = "Valid JPEG image", Input = "attach photo.jpg",
        Return = "Accepted as image/jpeg")]
    public void FN018_03_UTCID07_JpegAttachment_Accepted()
        => Assert.Equal("image/jpeg", SupportFiles.Normalize(new SupportAttachmentFile("photo.jpg", "image/jpeg", [255, 216, 255, 224, 0, 16, 74, 70, 73, 70, 0, 1, 1, 0, 0, 1])).ContentType);

    [Fact, UnitCase("FN-018-03", "UTCID08", "B", Pre = "Max 3 files per request", Input = "3 PNG files",
        Return = "All 3 accepted")]
    public void FN018_03_UTCID08_ThreeFiles_Accepted()
        => Assert.Equal(3, SupportFiles.NormalizeMany(Enumerable.Range(0, 3).Select(i => new SupportAttachmentFile($"a{i}.png", "image/png", Seed.Png())).ToList()).Count);

    // FN-018-04 (more)
    [Fact, UnitCase("FN-018-04", "UTCID05", "N", Pre = "Request OPEN", Input = "receiver replies",
        Return = "Status IN_PROGRESS")]
    public void FN018_04_UTCID05_ReceiverReplyStartsHandling()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0);
        request.Reply(receiver: true);
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, request.Status);
    }

    [Fact, UnitCase("FN-018-04", "UTCID06", "N", Pre = "Request IN_PROGRESS", Input = "Resolve(T0+1h, resolution text)",
        Return = "RESOLVED; ResolutionText and ResolvedAt recorded")]
    public void FN018_04_UTCID06_ResolveRecordsResult()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0);
        request.Reply(receiver: true);
        request.Resolve(T0.AddHours(1), "Da cap nhat");
        Assert.Equal("Da cap nhat", request.ResolutionText);
        Assert.Equal(T0.AddHours(1), request.ResolvedAt);
    }

    [Fact, UnitCase("FN-018-04", "UTCID07", "A", Pre = "Request already RESOLVED", Input = "Resolve() again",
        Return = "Status RESOLVED", Exception = "DomainValidationException")]
    public void FN018_04_UTCID07_ResolveTwice_Rejected()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0);
        request.Reply(receiver: true);
        request.Resolve(T0, "Xong");
        Assert.Throws<DomainValidationException>(() => request.Resolve(T0, "Xong lan 2"));
    }

    [Fact, UnitCase("FN-018-04", "UTCID08", "B", Pre = "Request IN_PROGRESS", Input = "Resolve with whitespace-only resolution",
        Return = "Status IN_PROGRESS", Exception = "DomainValidationException")]
    public void FN018_04_UTCID08_ResolveWhitespace_Rejected()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0);
        request.Reply(receiver: true);
        Assert.Throws<DomainValidationException>(() => request.Resolve(T0, "   "));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, request.Status);
    }

    // FN-018-05 (more)
    [Fact, UnitCase("FN-018-05", "UTCID05", "A", Pre = "Request reopened (IN_PROGRESS)", Input = "Reopen() again",
        Return = "Status IN_PROGRESS", Exception = "DomainValidationException")]
    public void FN018_05_UTCID05_ReopenTwice_Rejected()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0);
        request.Reply(receiver: true);
        request.Resolve(T0, "Da xu ly");
        request.Reopen();
        Assert.Throws<DomainValidationException>(() => request.Reopen());
    }

    [Fact, UnitCase("FN-018-05", "UTCID06", "N", Pre = "Request RESOLVED at T0", Input = "Reopen()",
        Return = "IN_PROGRESS; ResolvedAt cleared")]
    public void FN018_05_UTCID06_ReopenClearsResolution()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0);
        request.Reply(receiver: true);
        request.Resolve(T0, "Da xu ly");
        request.Reopen();
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, request.Status);
        Assert.Null(request.ResolvedAt);
    }

    [Fact, UnitCase("FN-018-05", "UTCID07", "N", Pre = "Owner of C1 with one request", Input = "open own request",
        Return = "Request returned")]
    public async Task FN018_05_UTCID07_OwnerOpensOwnRequest()
    {
        var company = Guid.NewGuid();
        var request = SupportRequest.CreateForCompany(company, Guid.NewGuid(), "Hoi phi", "y", T0);
        _support.Requests.Add(request);
        Assert.Equal(request.SupportRequestId, (await Company(TestAccount.Business(company)).GetAsync(company, request.SupportRequestId, default)).SupportRequestId);
    }
    [Fact, UnitCase("FN-016-01", "UTCID16", "N", Pre = "AA with read permission", Input = "subscription history page=2; pageSize=50",
        Return = "Repository asked for page 2")]
    public async Task FN016_01_UTCID16_HistorySecondPage()
    {
        var (service, repo, tenant) = Manage();
        await service.GetPageAsync(tenant, 2, 50, default);
        Assert.Equal(["page"], repo.Calls);
    }
}
