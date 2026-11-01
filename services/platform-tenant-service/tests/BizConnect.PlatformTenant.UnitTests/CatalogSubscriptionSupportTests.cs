using BizConnect.PlatformTenant.API.Controllers;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.Testing;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

/// <summary>FN-015 platform plans, FN-016 subscriptions, FN-017 features and quotas, FN-018 support, FN-019 system health.</summary>
public sealed partial class CatalogSubscriptionSupportTests
{
    private static readonly DateTimeOffset T0 = FixedClock.T0;

    private sealed class CatalogStore : IPlatformCatalogRepository
    {
        public readonly List<PlatformPlan> Plans = new();
        public readonly List<FeatureDefinition> Features = new();
        public readonly List<QuotaDefinition> Quotas = new();
        public readonly List<PlanVersion> Versions = new();
        public Task<PlatformPlan?> GetPlanWithVersionsAsync(Guid planId, CancellationToken ct) => Task.FromResult(Plans.FirstOrDefault(p => p.PlanId == planId));
        public Task<IReadOnlyList<PlatformPlan>> GetActivePlansWithVersionsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PlatformPlan>>(Plans.Where(p => p.Status == CatalogStatus.ACTIVE).ToList());
        public Task<PlatformPlan?> GetActivePlanWithVersionsAsync(Guid planId, CancellationToken ct) => Task.FromResult(Plans.FirstOrDefault(p => p.PlanId == planId && p.Status == CatalogStatus.ACTIVE));
        public Task<PlatformPlan?> GetPlanForUpdateAsync(Guid planId, CancellationToken ct) => GetPlanWithVersionsAsync(planId, ct);
        public Task<IReadOnlyList<PlatformPlan>> GetPlansAsync(CatalogStatus? status, CancellationToken ct) => Task.FromResult<IReadOnlyList<PlatformPlan>>(Plans.Where(p => status == null || p.Status == status).ToList());
        public Task<bool> PlanCodeExistsAsync(string code, CancellationToken ct) => Task.FromResult(Plans.Any(p => p.Code == code));
        public Task AddPlanAsync(PlatformPlan plan, CancellationToken ct) { Plans.Add(plan); return Task.CompletedTask; }
        public Task SaveConfiguredPlanAsync(PlatformPlan plan, bool creating, PlanConfigurationRequest configuration, DateTimeOffset now, CancellationToken ct) { if (creating) Plans.Add(plan); return Task.CompletedTask; }
        public Task<IReadOnlyList<FeatureDefinition>> GetFeaturesAsync(CatalogStatus? status, CancellationToken ct) => Task.FromResult<IReadOnlyList<FeatureDefinition>>(Features.Where(f => status == null || f.Status == status).ToList());
        public Task<FeatureDefinition?> GetFeatureForUpdateAsync(Guid featureId, CancellationToken ct) => Task.FromResult(Features.FirstOrDefault(f => f.FeatureId == featureId));
        public Task<IReadOnlyList<FeatureDefinition>> GetFeaturesByIdsAsync(IReadOnlyCollection<Guid> featureIds, CancellationToken ct) => Task.FromResult<IReadOnlyList<FeatureDefinition>>(Features.Where(f => featureIds.Contains(f.FeatureId)).ToList());
        public Task<bool> FeatureCodeExistsAsync(string code, CancellationToken ct) => Task.FromResult(Features.Any(f => f.Code == code));
        public Task AddFeatureAsync(FeatureDefinition feature, CancellationToken ct) { Features.Add(feature); return Task.CompletedTask; }
        public Task<IReadOnlyList<QuotaDefinition>> GetQuotasAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<QuotaDefinition>>(Quotas);
        public Task<QuotaDefinition?> GetQuotaForUpdateAsync(Guid quotaId, CancellationToken ct) => Task.FromResult(Quotas.FirstOrDefault(q => q.QuotaId == quotaId));
        public Task<IReadOnlyList<QuotaDefinition>> GetQuotasByIdsAsync(IReadOnlyCollection<Guid> quotaIds, CancellationToken ct) => Task.FromResult<IReadOnlyList<QuotaDefinition>>(Quotas.Where(q => quotaIds.Contains(q.QuotaId)).ToList());
        public Task<bool> QuotaCodeExistsAsync(string code, CancellationToken ct) => Task.FromResult(Quotas.Any(q => q.Code == code));
        public Task AddQuotaAsync(QuotaDefinition quota, CancellationToken ct) { Quotas.Add(quota); return Task.CompletedTask; }
        public Task AddPlanVersionAtomicAsync(PlanVersion planVersion, CancellationToken ct, bool assignVersionNumber = false)
        { if (assignVersionNumber) planVersion.AssignNewVersionNumber(Versions.Count + 1); Versions.Add(planVersion); return Task.CompletedTask; }
        /// <summary>Loads navigations like the EF query (Include Feature/Quota).</summary>
        public Task<PlanVersion?> GetPlanVersionWithDetailsAsync(Guid planVersionId, CancellationToken ct)
        {
            var version = Versions.FirstOrDefault(v => v.PlanVersionId == planVersionId);
            foreach (var item in version?.Features ?? [])
                typeof(PlanVersionFeature).GetProperty(nameof(PlanVersionFeature.Feature))!.SetValue(item, Features.Single(f => f.FeatureId == item.FeatureId));
            foreach (var item in version?.Quotas ?? [])
                typeof(PlanVersionQuota).GetProperty(nameof(PlanVersionQuota.Quota))!.SetValue(item, Quotas.Single(q => q.QuotaId == item.QuotaId));
            return Task.FromResult(version);
        }
        public Task SaveChangesAsync(CancellationToken ct) => Task.CompletedTask;
        public Task DeleteDefinitionAsync(Guid id, bool feature, CancellationToken ct) => Task.CompletedTask;
    }

    private readonly CatalogStore _catalog = new();
    private PlatformCatalogService Catalog() => new(_catalog, new FixedClock());
    private PlatformPlan SeedPlan()
    {
        var plan = PlatformPlan.Create("BASIC", "Goi co ban", null, CatalogStatus.ACTIVE, T0.AddDays(-10));
        _catalog.Plans.Add(plan);
        return plan;
    }

    // FN-015-01 Create and update platform plans
    [Fact, UnitCase("FN-015-01", "UTCID01", "N", Pre = "No plan with code STANDARD", Input = "code=STANDARD; name='Goi tieu chuan'; status=ACTIVE",
        Return = "Plan created with code STANDARD")]
    public async Task FN015_01_UTCID01_CreatePlan()
    {
        var plan = await Catalog().CreatePlanAsync(new CreatePlatformPlanRequest("STANDARD", "Goi tieu chuan", null, CatalogStatus.ACTIVE), default);
        Assert.Equal("STANDARD", plan.Code);
        Assert.Single(_catalog.Plans);
    }

    [Fact, UnitCase("FN-015-01", "UTCID02", "A", Pre = "Plan BASIC exists", Input = "code=BASIC",
        Return = "No new plan", Exception = "ConflictException")]
    public async Task FN015_01_UTCID02_DuplicateCode_Conflict()
    {
        SeedPlan();
        await Assert.ThrowsAsync<ConflictException>(() => Catalog().CreatePlanAsync(new CreatePlatformPlanRequest("BASIC", "Trung", null, CatalogStatus.ACTIVE), default));
    }

    [Fact, UnitCase("FN-015-01", "UTCID03", "N", Pre = "Plan BASIC ACTIVE", Input = "update name='Goi co ban 2026'; status=INACTIVE",
        Return = "Name and status updated")]
    public async Task FN015_01_UTCID03_UpdatePlan()
    {
        var plan = SeedPlan();
        var view = await Catalog().UpdatePlanAsync(plan.PlanId, new UpdatePlatformPlanRequest("Goi co ban 2026", null, CatalogStatus.INACTIVE), default);
        Assert.Equal("Goi co ban 2026", view.Name);
        Assert.Equal(CatalogStatus.INACTIVE, view.Status);
    }

    [Fact, UnitCase("FN-015-01", "UTCID04", "A", Pre = "Unknown plan id", Input = "update",
        Return = "Nothing changed", Exception = "NotFoundException")]
    public async Task FN015_01_UTCID04_UpdateUnknown_NotFound()
        => await Assert.ThrowsAsync<NotFoundException>(() => Catalog().UpdatePlanAsync(Guid.NewGuid(), new UpdatePlatformPlanRequest("x", null, CatalogStatus.ACTIVE), default));

    // FN-015-02 Create price and benefits version
    private (PlatformPlan Plan, FeatureDefinition Feature, QuotaDefinition Quota) Configured()
    {
        var plan = SeedPlan();
        var feature = FeatureDefinition.Create("MEMBERSHIP_ACTIVATION", "Kich hoat hoi vien", null, CatalogStatus.ACTIVE);
        var quota = QuotaDefinition.Create("ACTIVE_MEMBERS", "Hoi vien hoat dong", "hội viên", null);
        _catalog.Features.Add(feature);
        _catalog.Quotas.Add(quota);
        return (plan, feature, quota);
    }
    private static CreatePlanVersionRequest Version(Guid feature, Guid quota, decimal price = 1_000_000m, decimal limit = 100) => new()
    {
        PriceAmount = price, BillingPeriod = BillingPeriod.YEARLY, EffectiveFrom = T0, EffectiveTo = T0.AddYears(1),
        Features = [new CreatePlanVersionFeatureRequest(feature)], Quotas = [new CreatePlanVersionQuotaRequest(quota, limit)]
    };

    [Fact, UnitCase("FN-015-02", "UTCID01", "N", Pre = "Plan BASIC; feature MEMBERSHIP_ACTIVATION; quota ACTIVE_MEMBERS", Input = "price=1,000,000; YEARLY; ACTIVE_MEMBERS=100",
        Return = "Version 1 created")]
    public async Task FN015_02_UTCID01_CreateVersion()
    {
        var (plan, feature, quota) = Configured();
        var version = await Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId), default);
        Assert.Equal(1, version.VersionNo);
        Assert.Equal(1_000_000m, version.PriceAmount);
    }

    [Fact, UnitCase("FN-015-02", "UTCID02", "B", Pre = "Price range 1,000–50,000,000 VND", Input = "price=999",
        Return = "No version", Exception = "ApplicationValidationException PLAN_PRICE_OUT_OF_RANGE")]
    public async Task FN015_02_UTCID02_PriceBelowMinimum_Rejected()
    {
        var (plan, feature, quota) = Configured();
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId, price: 999), default));
        Assert.Equal("PLAN_PRICE_OUT_OF_RANGE", ex.Code);
    }

    [Fact, UnitCase("FN-015-02", "UTCID03", "B", Pre = "Price range 1,000–50,000,000 VND", Input = "price=50,000,000 (maximum)",
        Return = "Version created")]
    public async Task FN015_02_UTCID03_PriceAtMaximum_Accepted()
    {
        var (plan, feature, quota) = Configured();
        Assert.Equal(50_000_000m, (await Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId, price: 50_000_000m), default)).PriceAmount);
    }

    [Fact, UnitCase("FN-015-02", "UTCID04", "A", Pre = "Plan configured", Input = "quota limit=-1",
        Return = "No version", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID04_NegativeLimit_Rejected()
    {
        var (plan, feature, quota) = Configured();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreatePlanVersionAsync(plan.PlanId, Version(feature.FeatureId, quota.QuotaId, limit: -1), default));
    }

    [Fact, UnitCase("FN-015-02", "UTCID05", "A", Pre = "Version dates", Input = "effectiveTo 1 second before effectiveFrom",
        Return = "No version", Exception = "DomainValidationException")]
    public void FN015_02_UTCID05_InvertedPeriod_Rejected()
        => Assert.Throws<DomainValidationException>(() => PlanVersion.Create(Guid.NewGuid(), 1, 1_000_000m, BillingPeriod.YEARLY, T0, T0.AddSeconds(-1), T0, [], []));

    [Fact, UnitCase("FN-015-02", "UTCID06", "B", Pre = "Max 8 AI models per version", Input = "9 AI models",
        Return = "No version", Exception = "DomainValidationException")]
    public void FN015_02_UTCID06_TooManyAiModels_Rejected()
        => Assert.Throws<DomainValidationException>(() => PlanVersion.Create(Guid.NewGuid(), 1, 1_000_000m, BillingPeriod.YEARLY, T0, T0.AddYears(1), T0, [], [],
            Enumerable.Range(1, 9).Select(i => new PlanAiModel($"provider_{i}", $"model_{i}")).ToList()));

    [Fact, UnitCase("FN-015-02", "UTCID07", "B", Pre = "AI concurrent requests allowed 1–16", Input = "AI_CONCURRENT_REQUESTS=16, then 17",
        Return = "16 accepted; 17 rejected", Exception = "ApplicationValidationException PLAN_AI_CAPACITY_OUT_OF_RANGE (17)")]
    public void FN015_02_UTCID07_AiConcurrencyBoundary()
    {
        ImplementedCatalog.ValidateAiLimit(ImplementedCatalog.AiConcurrentRequests, 16);
        var ex = Assert.Throws<ApplicationValidationException>(() => ImplementedCatalog.ValidateAiLimit(ImplementedCatalog.AiConcurrentRequests, 17));
        Assert.Equal("PLAN_AI_CAPACITY_OUT_OF_RANGE", ex.Code);
    }

    // FN-015-03 Manage feature and quota catalog
    [Fact, UnitCase("FN-015-03", "UTCID01", "N", Pre = "EVENT_CREATION not yet defined", Input = "create feature code=EVENT_CREATION",
        Return = "Feature ACTIVE created")]
    public async Task FN015_03_UTCID01_CreateImplementedFeature()
    {
        var feature = await Catalog().CreateFeatureAsync(new CreateFeatureDefinitionRequest("EVENT_CREATION", "Tao su kien", null, CatalogStatus.ACTIVE), default);
        Assert.Equal("EVENT_CREATION", feature.Code);
    }

    [Fact, UnitCase("FN-015-03", "UTCID02", "A", Pre = "Only implemented capabilities allowed", Input = "create feature code=FLYING_CARS",
        Return = "No feature", Exception = "ApplicationValidationException")]
    public async Task FN015_03_UTCID02_UnknownFeature_Rejected()
        => await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().CreateFeatureAsync(new CreateFeatureDefinitionRequest("FLYING_CARS", "x", null, CatalogStatus.ACTIVE), default));

    [Fact, UnitCase("FN-015-03", "UTCID03", "A", Pre = "Core feature MEMBERSHIP_ACTIVATION exists", Input = "update status=INACTIVE",
        Return = "Status ACTIVE", Exception = "ApplicationValidationException")]
    public async Task FN015_03_UTCID03_DeactivateCoreFeature_Rejected()
    {
        var (_, feature, _) = Configured();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Catalog().UpdateFeatureAsync(feature.FeatureId, new UpdateFeatureDefinitionRequest("x", null, CatalogStatus.INACTIVE), default));
    }

    [Fact, UnitCase("FN-015-03", "UTCID04", "N", Pre = "EVENTS_PER_MONTH not yet defined", Input = "create quota code=EVENTS_PER_MONTH; unit typed 'abc'",
        Return = "Quota created with system unit 'sự kiện/tháng'")]
    public async Task FN015_03_UTCID04_CreateQuota_UsesSystemUnit()
    {
        var quota = await Catalog().CreateQuotaAsync(new CreateQuotaDefinitionRequest("EVENTS_PER_MONTH", "Su kien moi thang", "abc", null), default);
        Assert.Equal("sự kiện/tháng", quota.Unit);
    }

    [Fact, UnitCase("FN-015-03", "UTCID05", "A", Pre = "Quota ACTIVE_MEMBERS exists", Input = "create quota code=ACTIVE_MEMBERS",
        Return = "No duplicate", Exception = "ConflictException")]
    public async Task FN015_03_UTCID05_DuplicateQuota_Conflict()
    {
        Configured();
        await Assert.ThrowsAsync<ConflictException>(() => Catalog().CreateQuotaAsync(new CreateQuotaDefinitionRequest("ACTIVE_MEMBERS", "x", "x", null), default));
    }

    // FN-016-01 View plan, current term and upcoming renewal
    private static TenantSubscription ActiveMonthly()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        sub.Activate(T0, BillingPeriod.MONTHLY);
        return sub;
    }

    [Fact, UnitCase("FN-016-01", "UTCID01", "N", Pre = "ACTIVE monthly term from T0", Input = "IsCurrentAt(T0 + 15 days)",
        Return = "true")]
    public void FN016_01_UTCID01_CurrentMidTerm() => Assert.True(ActiveMonthly().IsCurrentAt(T0.AddDays(15)));

    [Fact, UnitCase("FN-016-01", "UTCID02", "B", Pre = "ACTIVE monthly term", Input = "IsCurrentAt(EndsAt - 1s) and IsCurrentAt(EndsAt)",
        Return = "true at EndsAt-1s; false at EndsAt")]
    public void FN016_01_UTCID02_TermBoundary()
    {
        var sub = ActiveMonthly();
        Assert.True(sub.IsCurrentAt(sub.EndsAt.AddSeconds(-1)));
        Assert.False(sub.IsCurrentAt(sub.EndsAt));
    }

    [Fact, UnitCase("FN-016-01", "UTCID03", "N", Pre = "Term PENDING_PAYMENT", Input = "IsCurrentAt(T0 + 1 day)",
        Return = "false (unpaid term never counts)")]
    public void FN016_01_UTCID03_UnpaidNotCurrent()
        => Assert.False(TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0).IsCurrentAt(T0.AddDays(1)));

    [Fact, UnitCase("FN-016-01", "UTCID04", "A", Pre = "Staff without TENANT_SUBSCRIPTION_READ", Input = "get current subscription",
        Return = "Repository not called", Exception = "ForbiddenException")]
    public async Task FN016_01_UTCID04_ReadWithoutPermission_Forbidden()
    {
        var tenant = Guid.NewGuid();
        var repo = new RecordingSubscriptions();
        var service = new SubscriptionService(repo, new TenantAccessAuthorizer(TestAccount.Association(tenant)), new FixedClock());
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetCurrentAsync(tenant, default));
        Assert.Empty(repo.Calls);
    }

    // FN-016-02 Purchase renewal or change plan
    private static (SubscriptionService Service, RecordingSubscriptions Repo, Guid Tenant) Manage()
    {
        var tenant = Guid.NewGuid();
        var repo = new RecordingSubscriptions();
        var account = TestAccount.Association(tenant, TenantPermissions.SubscriptionRead, TenantPermissions.SubscriptionManage);
        return (new SubscriptionService(repo, new TenantAccessAuthorizer(account), new FixedClock()), repo, tenant);
    }

    [Fact, UnitCase("FN-016-02", "UTCID01", "N", Pre = "ACTIVE yearly term ending T0+1y", Input = "CreateNext(RENEW, starts=T0+1y)",
        Return = "Next term PENDING_PAYMENT starting at end of current term")]
    public void FN016_02_UTCID01_RenewCreatesFollowingTerm()
    {
        var next = TenantSubscription.CreateNext(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0.AddYears(1), T0, SubscriptionOperation.RENEW);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, next.Status);
        Assert.Equal(T0.AddYears(1), next.StartsAt);
    }

    [Fact, UnitCase("FN-016-02", "UTCID02", "A", Pre = "AA with TENANT_SUBSCRIPTION_MANAGE", Input = "change plan without accepting loss of remaining time",
        Return = "Repository not called", Exception = "ApplicationValidationException")]
    public async Task FN016_02_UTCID02_ChangePlanWithoutConsent_Rejected()
    {
        var (service, repo, tenant) = Manage();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.CreateNextAsync(tenant, Guid.NewGuid(), SubscriptionOperation.CHANGE_PLAN, default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-016-02", "UTCID03", "N", Pre = "AA with TENANT_SUBSCRIPTION_MANAGE", Input = "change plan; acceptRemainingTimeLoss=true",
        Return = "Repository asked to create CHANGE_PLAN term activated after payment")]
    public async Task FN016_02_UTCID03_ChangePlanWithConsent()
    {
        var (service, repo, tenant) = Manage();
        await service.CreateNextAsync(tenant, Guid.NewGuid(), SubscriptionOperation.CHANGE_PLAN, default, acceptRemainingTimeLoss: true);
        Assert.Equal("next:CHANGE_PLAN:True", Assert.Single(repo.Calls));
    }

    [Fact, UnitCase("FN-016-02", "UTCID04", "A", Pre = "Renewal preview not opened", Input = "renew with empty expected ids",
        Return = "Repository not called", Exception = "ApplicationValidationException")]
    public async Task FN016_02_UTCID04_RenewWithoutPreview_Rejected()
    {
        var (service, repo, tenant) = Manage();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.RenewAsync(tenant, new RenewSubscriptionRequest(Guid.Empty, Guid.Empty), default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-016-02", "UTCID05", "B", Pre = "Leap-day start 29/02/2028", Input = "YEARLY term",
        Return = "Ends 28/02/2029")]
    public void FN016_02_UTCID05_YearlyFromLeapDay()
        => Assert.Equal(new DateTimeOffset(2029, 2, 28, 0, 0, 0, TimeSpan.Zero),
            TenantSubscription.CalculateEndsAt(new DateTimeOffset(2028, 2, 29, 0, 0, 0, TimeSpan.Zero), BillingPeriod.YEARLY));

    // FN-016-03 Reconcile, activate immediately or cancel a term
    [Fact, UnitCase("FN-016-03", "UTCID01", "N", Pre = "Term PENDING_PAYMENT; Billing verified invoice INV1", Input = "ConfirmVerifiedPayment(INV1) then Activate()",
        Return = "Status ACTIVE")]
    public void FN016_03_UTCID01_VerifiedPaymentActivates() => Assert.Equal(TenantSubscriptionStatus.ACTIVE, ActiveMonthly().Status);

    [Fact, UnitCase("FN-016-03", "UTCID02", "A", Pre = "Client claims paid but no verified invoice", Input = "Activate()",
        Return = "Status PENDING_PAYMENT", Exception = "DomainValidationException")]
    public void FN016_03_UTCID02_ActivateWithoutVerifiedPayment_Rejected()
        => Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0).Activate(T0, BillingPeriod.YEARLY));

    [Fact, UnitCase("FN-016-03", "UTCID03", "A", Pre = "Term already paid", Input = "CancelUnpaidPurchase()",
        Return = "Not cancelled", Exception = "DomainValidationException")]
    public void FN016_03_UTCID03_CancelPaidTerm_Rejected()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.YEARLY, T0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        Assert.Throws<DomainValidationException>(() => sub.CancelUnpaidPurchase(T0));
    }

    [Fact, UnitCase("FN-016-03", "UTCID04", "N", Pre = "Paid CHANGE_PLAN term; old term ACTIVE", Input = "ActivatePaidReplacement(); EndForReplacement(old)",
        Return = "New term ACTIVE; old term CANCELLED")]
    public void FN016_03_UTCID04_ReplacementSwapsTerms()
    {
        var old = ActiveMonthly();
        var replacement = TenantSubscription.CreateNext(old.TenantId, Guid.NewGuid(), BillingPeriod.YEARLY, T0, T0, SubscriptionOperation.CHANGE_PLAN);
        replacement.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        Assert.True(replacement.ActivatePaidReplacement(T0, BillingPeriod.YEARLY));
        old.EndForReplacement(T0.AddMinutes(1));
        Assert.Equal(TenantSubscriptionStatus.CANCELLED, old.Status);
    }

    [Fact, UnitCase("FN-016-03", "UTCID05", "A", Pre = "AA with manage permission", Input = "activate now without accepting loss of remaining time",
        Return = "Repository not called", Exception = "ApplicationValidationException")]
    public async Task FN016_03_UTCID05_ActivateNowWithoutConsent_Rejected()
    {
        var (service, repo, tenant) = Manage();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.ActivateNowAsync(tenant, Guid.NewGuid(), new ActivateSubscriptionNowRequest(), default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-016-03", "UTCID06", "A", Pre = "Billing synchronization not configured", Input = "reconcile term",
        Return = "No change", Exception = "ServiceUnavailableException")]
    public async Task FN016_03_UTCID06_ReconcileWithoutSync_Unavailable()
    {
        var (service, _, tenant) = Manage();
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => service.ReconcileAsync(tenant, Guid.NewGuid(), default));
    }

    // FN-017-01 View features, quotas and usage
    private static (TenantOperationsService Service, RecordingOperations Repo, Guid Tenant) Operations(params string[] permissions)
    {
        var tenant = Guid.NewGuid();
        var repo = new RecordingOperations();
        var account = TestAccount.Association(tenant, permissions);
        return (new TenantOperationsService(repo, new TenantAccessAuthorizer(account), account, new FixedClock()), repo, tenant);
    }

    [Fact, UnitCase("FN-017-01", "UTCID01", "N", Pre = "AA with TENANT_FEATURE_READ", Input = "effective features",
        Return = "Repository evaluates entitlements at T0")]
    public async Task FN017_01_UTCID01_EffectiveFeatures()
    {
        var (service, repo, tenant) = Operations(TenantPermissions.FeatureRead);
        await service.GetEffectiveFeaturesAsync(tenant, default);
        Assert.Equal("features", Assert.Single(repo.Calls));
    }

    [Fact, UnitCase("FN-017-01", "UTCID02", "A", Pre = "Staff without TENANT_QUOTA_READ", Input = "effective quotas",
        Return = "Repository not called", Exception = "ForbiddenException")]
    public async Task FN017_01_UTCID02_QuotasWithoutPermission_Forbidden()
    {
        var (service, repo, tenant) = Operations(TenantPermissions.FeatureRead);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetEffectiveQuotasAsync(tenant, default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-017-01", "UTCID03", "B", Pre = "AA with TENANT_USAGE_READ", Input = "periodStart=T0; periodEnd=T0 (equal)",
        Return = "Repository not called", Exception = "ApplicationValidationException")]
    public async Task FN017_01_UTCID03_UsageEmptyPeriod_Rejected()
    {
        var (service, repo, tenant) = Operations(TenantPermissions.UsageRead);
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.GetUsageAsync(tenant, null, T0, T0, default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-017-01", "UTCID04", "A", Pre = "Operator of another association", Input = "effective features of tenant T1",
        Return = "Repository not called", Exception = "ForbiddenException")]
    public async Task FN017_01_UTCID04_OtherTenant_Forbidden()
    {
        var (service, repo, _) = Operations(TenantPermissions.FeatureRead);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetEffectiveFeaturesAsync(Guid.NewGuid(), default));
        Assert.Empty(repo.Calls);
    }

    // FN-017-02 Configure association features
    [Fact, UnitCase("FN-017-02", "UTCID01", "N", Pre = "AA with TENANT_FEATURE_CONFIGURE", Input = "featureCode=VOTING; enabled=false",
        Return = "Preference saved")]
    public async Task FN017_02_UTCID01_TurnOffFeature()
    {
        var (service, repo, tenant) = Operations(TenantPermissions.FeatureConfigure);
        await service.SetFeaturePreferenceAsync(tenant, "VOTING", new UpdateTenantFeaturePreferenceRequest(false), default);
        Assert.Equal("set:VOTING:False", Assert.Single(repo.Calls));
    }

    [Fact, UnitCase("FN-017-02", "UTCID02", "A", Pre = "Staff with read only", Input = "featureCode=VOTING; enabled=true",
        Return = "Repository not called", Exception = "ForbiddenException")]
    public async Task FN017_02_UTCID02_ConfigureWithoutPermission_Forbidden()
    {
        var (service, repo, tenant) = Operations(TenantPermissions.FeatureRead);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.SetFeaturePreferenceAsync(tenant, "VOTING", new UpdateTenantFeaturePreferenceRequest(true), default));
        Assert.Empty(repo.Calls);
    }

    [Fact, UnitCase("FN-017-02", "UTCID03", "N", Pre = "Setting feature.VOTING.enabled = true", Input = "TenantSetting.Update(enabled=false)",
        Return = "IsEnabled=false")]
    public void FN017_02_UTCID03_SettingEntityUpdate()
    {
        var setting = TenantSetting.Create(Guid.NewGuid(), "feature.VOTING.enabled", true, T0);
        setting.Update(false, T0.AddMinutes(1));
        Assert.False(setting.IsEnabled);
    }

    [Fact, UnitCase("FN-017-02", "UTCID04", "A", Pre = "Only canonical keys feature.<CODE>.enabled", Input = "TenantSetting.Create(key='VOTING')",
        Return = "No setting", Exception = "DomainValidationException")]
    public void FN017_02_UTCID04_NonCanonicalKey_Rejected()
        => Assert.Throws<DomainValidationException>(() => TenantSetting.Create(Guid.NewGuid(), "VOTING", true, T0));

    // FN-018-01 Send a request to the correct handling party
    private readonly SupportStore _support = new();
    private CompanySupportService Company(TestAccount account) => new(_support, _support, new DirectoryQueries(), account, new FixedClock(), _support, _support);

    [Fact, UnitCase("FN-018-01", "UTCID01", "N", Pre = "Business owner of C1, member of association T1", Input = "subject='Hoi phi'; recipient=T1",
        Return = "Request OPEN in T1's inbox (BUSINESS_TO_AA)")]
    public async Task FN018_01_UTCID01_BusinessToAssociation()
    {
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        _support.CompanyTenants.Add(tenant); _support.TenantNames[tenant] = "HHDN Hà Nội";
        var view = await Company(TestAccount.Business(company)).CreateAsync(company, new CreateSupportRequest("Hoi phi", "Can ho tro hoi phi", tenant), default);
        Assert.Equal(SupportChannel.BUSINESS_TO_AA, view.Channel);
        Assert.Equal(SupportRequestStatus.OPEN, view.Status);
    }

    [Fact, UnitCase("FN-018-01", "UTCID02", "A", Pre = "Business has no membership in T2", Input = "recipient=T2",
        Return = "No request", Exception = "ForbiddenException")]
    public async Task FN018_01_UTCID02_UnrelatedAssociation_Forbidden()
    {
        var company = Guid.NewGuid();
        await Assert.ThrowsAsync<ForbiddenException>(() => Company(TestAccount.Business(company)).CreateAsync(company, new CreateSupportRequest("Hoi phi", "x", Guid.NewGuid()), default));
        Assert.Empty(_support.Requests);
    }

    [Fact, UnitCase("FN-018-01", "UTCID03", "N", Pre = "AA with TENANT_SUPPORT_CREATE", Input = "subject='Loi thanh toan'; no recipient",
        Return = "Request to BizConnect (AA_TO_SA)")]
    public async Task FN018_01_UTCID03_AssociationToPlatform()
    {
        var tenant = Guid.NewGuid();
        var account = TestAccount.Association(tenant, TenantPermissions.SupportCreate);
        var view = await new SupportService(_support, new TenantAccessAuthorizer(account), account, new FixedClock()).CreateAsync(tenant, new CreateSupportRequest("Loi thanh toan", "Mo ta"), default);
        Assert.Equal(SupportChannel.AA_TO_SA, view.Channel);
    }

    [Fact, UnitCase("FN-018-01", "UTCID04", "B", Pre = "Subject max 200 chars", Input = "subject of 200 then 201 chars",
        Return = "200 accepted; 201 rejected", Exception = "DomainValidationException (201)")]
    public void FN018_01_UTCID04_SubjectLengthBoundary()
    {
        Assert.Equal(200, SupportRequest.Create(Guid.NewGuid(), Guid.NewGuid(), new string('S', 200), "x", T0).Subject.Length);
        Assert.Throws<DomainValidationException>(() => SupportRequest.Create(Guid.NewGuid(), Guid.NewGuid(), new string('S', 201), "x", T0));
    }

    [Fact, UnitCase("FN-018-01", "UTCID05", "A", Pre = "Actor is Super Admin", Input = "create tenant support request",
        Return = "No request", Exception = "ForbiddenException")]
    public async Task FN018_01_UTCID05_SuperAdminCannotCreateTenantRequest()
    {
        var sa = TestAccount.SuperAdmin();
        await Assert.ThrowsAsync<ForbiddenException>(() => new SupportService(_support, new TenantAccessAuthorizer(sa), sa, new FixedClock()).CreateAsync(Guid.NewGuid(), new CreateSupportRequest("x", "y"), default));
    }

    // FN-018-02 View requests and start handling
    private (AssociationSupportService Service, SupportRequest Request, Guid Tenant) Inbox()
    {
        var tenant = Guid.NewGuid();
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Hoi phi", "Chi tiet", T0, tenant);
        _support.Requests.Add(request);
        var aa = TestAccount.Association(tenant, TenantPermissions.SupportRead, TenantPermissions.SupportCreate);
        return (new AssociationSupportService(_support, _support, new TenantAccessAuthorizer(aa), aa, new FixedClock()), request, tenant);
    }

    [Fact, UnitCase("FN-018-02", "UTCID01", "N", Pre = "AA of T1; one business request to T1", Input = "open request detail",
        Return = "Request returned with status OPEN")]
    public async Task FN018_02_UTCID01_AaViewsInboxRequest()
    {
        var (service, request, tenant) = Inbox();
        Assert.Equal(SupportRequestStatus.OPEN, (await service.GetAsync(tenant, request.SupportRequestId, default)).Status);
    }

    [Fact, UnitCase("FN-018-02", "UTCID02", "N", Pre = "Request OPEN", Input = "AA replies 'Da tiep nhan'",
        Return = "Status IN_PROGRESS (first receiver reply)")]
    public async Task FN018_02_UTCID02_FirstReplyStartsHandling()
    {
        var (service, request, tenant) = Inbox();
        var view = await service.ApplyAsync(tenant, request.SupportRequestId, "REPLY", new SupportReplyInput(Guid.NewGuid(), 0, "Da tiep nhan"), default);
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, view.Status);
    }

    [Fact, UnitCase("FN-018-02", "UTCID03", "A", Pre = "Staff without ASSOCIATION_ADMIN role", Input = "list inbox",
        Return = "No data", Exception = "ForbiddenException")]
    public async Task FN018_02_UTCID03_NonAdminCannotUseInbox()
    {
        var tenant = Guid.NewGuid();
        var staff = new TestAccount { TenantId = tenant };
        staff.PermissionSet.Add(TenantPermissions.SupportRead);
        await Assert.ThrowsAsync<ForbiddenException>(() => new AssociationSupportService(_support, _support, new TenantAccessAuthorizer(staff), staff, new FixedClock()).ListAsync(tenant, 1, 20, default));
    }

    [Fact, UnitCase("FN-018-02", "UTCID04", "B", Pre = "AA of T1", Input = "messages page size 51 (max 50)",
        Return = "No data", Exception = "ApplicationValidationException")]
    public async Task FN018_02_UTCID04_MessagePageTooLarge_Rejected()
    {
        var (service, request, tenant) = Inbox();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.MessagesAsync(tenant, request.SupportRequestId, 1, 51, default));
    }

    // FN-018-03 Exchange messages and add photos
    [Fact, UnitCase("FN-018-03", "UTCID01", "N", Pre = "Request OPEN", Input = "requester replies",
        Return = "Status stays OPEN")]
    public void FN018_03_UTCID01_RequesterReplyKeepsOpen()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Ho tro", "x", T0);
        request.Reply(receiver: false);
        Assert.Equal(SupportRequestStatus.OPEN, request.Status);
    }

    [Fact, UnitCase("FN-018-03", "UTCID02", "N", Pre = "Valid PNG image", Input = "attach screenshot.png (40 bytes)",
        Return = "Accepted as image/png")]
    public void FN018_03_UTCID02_PngAttachment_Accepted()
        => Assert.Equal("image/png", SupportFiles.Normalize(new SupportAttachmentFile("C:\\tmp\\screenshot.png", "image/png", Seed.Png())).ContentType);

    [Fact, UnitCase("FN-018-03", "UTCID03", "A", Pre = "Only PNG/JPEG/WebP allowed", Input = "file.pdf with application/pdf",
        Return = "Rejected", Exception = "ApplicationValidationException")]
    public void FN018_03_UTCID03_PdfAttachment_Rejected()
        => Assert.Throws<ApplicationValidationException>(() => SupportFiles.Normalize(new SupportAttachmentFile("file.pdf", "application/pdf", System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 xxxxxxxx"))));

    [Fact, UnitCase("FN-018-03", "UTCID04", "B", Pre = "Max 3 files per request", Input = "4 PNG files",
        Return = "Rejected", Exception = "ApplicationValidationException")]
    public void FN018_03_UTCID04_FourFiles_Rejected()
        => Assert.Throws<ApplicationValidationException>(() => SupportFiles.NormalizeMany(Enumerable.Range(0, 4).Select(i => new SupportAttachmentFile($"a{i}.png", "image/png", Seed.Png())).ToList()));

    [Fact, UnitCase("FN-018-03", "UTCID05", "A", Pre = "Request OPEN", Input = "reply with empty body",
        Return = "No message", Exception = "ApplicationValidationException")]
    public async Task FN018_03_UTCID05_EmptyReply_Rejected()
    {
        var (service, request, tenant) = Inbox();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.ApplyAsync(tenant, request.SupportRequestId, "REPLY", new SupportReplyInput(Guid.NewGuid(), 0, " "), default));
    }

    // FN-018-04 Resolve a request
    [Fact, UnitCase("FN-018-04", "UTCID01", "N", Pre = "Request IN_PROGRESS", Input = "resolve; resolution='Da cap nhat hoi phi'",
        Return = "Status RESOLVED; ResolvedAt=T0")]
    public async Task FN018_04_UTCID01_Resolve()
    {
        var (service, request, tenant) = Inbox();
        request.Reply(receiver: true);
        var view = await service.ApplyAsync(tenant, request.SupportRequestId, "RESOLVE", new SupportReplyInput(Guid.NewGuid(), 1, "Da cap nhat hoi phi"), default);
        Assert.Equal(SupportRequestStatus.RESOLVED, view.Status);
        Assert.Equal(T0, view.ResolvedAt);
    }

    [Fact, UnitCase("FN-018-04", "UTCID02", "A", Pre = "Request still OPEN (no receiver reply)", Input = "Resolve()",
        Return = "Status OPEN", Exception = "DomainValidationException")]
    public void FN018_04_UTCID02_ResolveOpen_Rejected()
        => Assert.Throws<DomainValidationException>(() => SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0).Resolve(T0, "Xong"));

    [Fact, UnitCase("FN-018-04", "UTCID03", "A", Pre = "Request IN_PROGRESS", Input = "Resolve(resolution='')",
        Return = "Status IN_PROGRESS", Exception = "DomainValidationException")]
    public void FN018_04_UTCID03_ResolveWithoutResult_Rejected()
    {
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0);
        request.Reply(receiver: true);
        Assert.Throws<DomainValidationException>(() => request.Resolve(T0, ""));
    }

    [Fact, UnitCase("FN-018-04", "UTCID04", "A", Pre = "Business requester", Input = "action=RESOLVE on own request",
        Return = "No change (requester cannot resolve)", Exception = "ApplicationValidationException")]
    public async Task FN018_04_UTCID04_RequesterCannotResolve()
    {
        var company = Guid.NewGuid();
        var request = SupportRequest.CreateForCompany(company, Guid.NewGuid(), "x", "y", T0);
        _support.Requests.Add(request);
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Company(TestAccount.Business(company)).ApplyAsync(company, request.SupportRequestId, "RESOLVE",
            new SupportReplyInput(Guid.NewGuid(), 0, "Tu dong"), default));
    }

    // FN-018-05 Reopen and track submitted requests
    [Fact, UnitCase("FN-018-05", "UTCID01", "N", Pre = "Business request RESOLVED", Input = "requester REOPEN with explanation",
        Return = "Status IN_PROGRESS; resolution cleared")]
    public async Task FN018_05_UTCID01_ReopenResolved()
    {
        var company = Guid.NewGuid();
        var request = SupportRequest.CreateForCompany(company, Guid.NewGuid(), "x", "y", T0);
        request.Reply(receiver: true);
        request.Resolve(T0, "Da xu ly");
        _support.Requests.Add(request);
        var view = await Company(TestAccount.Business(company)).ApplyAsync(company, request.SupportRequestId, "REOPEN", new SupportReplyInput(Guid.NewGuid(), 2, "Van con loi"), default);
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, view.Status);
        Assert.Null(view.ResolutionText);
    }

    [Fact, UnitCase("FN-018-05", "UTCID02", "A", Pre = "Request OPEN (not resolved)", Input = "Reopen()",
        Return = "Status OPEN", Exception = "DomainValidationException")]
    public void FN018_05_UTCID02_ReopenNotResolved_Rejected()
        => Assert.Throws<DomainValidationException>(() => SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0).Reopen());

    [Fact, UnitCase("FN-018-05", "UTCID03", "A", Pre = "Request belongs to company C2", Input = "owner of C1 opens it",
        Return = "No data", Exception = "NotFoundException")]
    public async Task FN018_05_UTCID03_OtherCompanyRequest_NotFound()
    {
        var mine = Guid.NewGuid();
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "x", "y", T0);
        _support.Requests.Add(request);
        await Assert.ThrowsAsync<NotFoundException>(() => Company(TestAccount.Business(mine)).GetAsync(mine, request.SupportRequestId, default));
    }

    [Fact, UnitCase("FN-018-05", "UTCID04", "A", Pre = "Actor is not BUSINESS_OWNER of C1", Input = "list C1 requests",
        Return = "No data", Exception = "ForbiddenException")]
    public async Task FN018_05_UTCID04_NotOwner_Forbidden()
    {
        var company = Guid.NewGuid();
        await Assert.ThrowsAsync<ForbiddenException>(() => Company(new TestAccount { CompanyId = company }).ListAsync(company, 1, 20, default));
    }

    // FN-019-02 Check system health
    private sealed class HealthReader(Exception? error = null) : ISystemHealthReader
    {
        public Task<SystemHealth> ReadAsync(CancellationToken ct) => error is null
            ? Task.FromResult(new SystemHealth(T0, 500, 0.05, [new ServiceHealth("iam", true, 3600, 120, 0.01, T0)]))
            : Task.FromException<SystemHealth>(error);
    }

    [Fact, UnitCase("FN-019-02", "UTCID01", "N", Pre = "Metrics source available", Input = "GET system health",
        Return = "200 with service list (iam reporting, p95=120 ms)")]
    public async Task FN019_02_UTCID01_HealthAvailable()
    {
        var ok = Assert.IsType<OkObjectResult>((await new SystemHealthController(new HealthReader()).Get(default)).Result);
        Assert.Equal("iam", Assert.Single(Assert.IsType<SystemHealth>(ok.Value).Services).Service);
    }

    [Fact, UnitCase("FN-019-02", "UTCID02", "A", Pre = "Metrics source times out", Input = "GET system health",
        Return = "503 problem 'Chưa đọc được số liệu giám sát'")]
    public async Task FN019_02_UTCID02_Timeout_Returns503()
        => Assert.Equal(503, ((ObjectResult)(await new SystemHealthController(new HealthReader(new TaskCanceledException())).Get(default)).Result!).StatusCode);

    [Fact, UnitCase("FN-019-02", "UTCID03", "A", Pre = "Metrics source unreachable", Input = "GET system health",
        Return = "503 problem")]
    public async Task FN019_02_UTCID03_HttpError_Returns503()
        => Assert.Equal(503, ((ObjectResult)(await new SystemHealthController(new HealthReader(new HttpRequestException("down"))).Get(default)).Result!).StatusCode);
}
