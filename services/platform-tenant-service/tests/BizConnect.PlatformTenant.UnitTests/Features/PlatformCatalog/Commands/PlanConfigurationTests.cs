using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.ValueObjects;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreatePlan;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.UpdatePlan;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands;

// FN-015-01 Create and update platform packages
public sealed class PlanConfigurationTests
{
    private readonly FakeCatalog _store = new();
    private readonly FakeTenantStore _tenant = new();
    private readonly FakeAiAdministration _ai = new();
    private readonly TestClock _clock = new();
    private PlatformCatalogActions Actions() => new(_store, _store, _store, _store, _tenant, _clock, new TenantOperationsActions(_tenant));

    private Task<PlatformPlanResponse> Create(PlanConfigurationRequest configuration, IAiAdministrationClient? ai = null) =>
        new CreatePlanCommandHandler(_store, _store, _clock, Actions(), ai).Handle(new(new("NEW_PLAN", "New plan", null, CatalogStatus.ACTIVE, configuration)), default);

    private Task<PlatformPlanResponse> Update(PlanConfigurationRequest configuration, Guid? planId = null) =>
        new UpdatePlanCommandHandler(_store, _store, _clock, Actions(), _ai).Handle(new(planId ?? _store.Plans[0].PlanId, new("Standard", null, CatalogStatus.ACTIVE, configuration)), default);

    private static PlanConfigurationRequest Config(decimal price = 200_000m, BillingPeriod period = BillingPeriod.YEARLY, DateTimeOffset? from = null, DateTimeOffset? to = null,
        IReadOnlyCollection<PlanConfigurationFeatureRequest>? features = null, Guid? expected = null, IReadOnlyList<PlanAiModel>? models = null) =>
        new(price, period, from, to, features ?? [new("VOTING", [])], expected, models);

    private static PlanConfigurationFeatureRequest Ai() => new("AI_ACCESS", [new("AI_QUESTIONS_PER_MEMBER_MONTH", 20)]);

    private void AiCatalog(string chatKind = "CHAT", bool enabled = true)
    {
        var provider = new AiProviderResponse(Guid.NewGuid(), "openai", "OpenAI", "https://api.example", enabled, TestData.Now, TestData.Now);
        _ai.Results[AiAdminOperation.Providers] = new[] { provider };
        _ai.Results[AiAdminOperation.Models] = new[] { new AiModelResponse(Guid.NewGuid(), provider.Id, "gpt", "GPT", "gpt", chatKind, null, null, true, TestData.Now, TestData.Now) };
    }

    private Guid Current => _store.Versions.Single().PlanVersionId;

    [Fact, UnitCase("FN-015-01", "UTCID07", "N", Pre = "No plan with code NEW_PLAN", Input = "Plan with VOTING feature, 200,000 VND/year",
        Return = "Plan and version 1 stored with the selected feature", Exception = "None")]
    public async Task FN015_01_UTCID07_CreatesPlanWithFirstVersion()
    {
        var result = await Create(Config());

        var plan = _store.Plans.Single(p => p.Code == "NEW_PLAN");
        var version = Assert.Single(plan.Versions);
        Assert.Equal((1, 200_000m, BillingPeriod.YEARLY), (version.VersionNo, version.PriceAmount, version.BillingPeriod));
        Assert.Equal("VOTING", Assert.Single(version.Features).Feature.Code);
        Assert.Equal(plan.PlanId, result.PlanId);
    }

    [Fact, UnitCase("FN-015-01", "UTCID08", "N", Pre = "Plan at version 1 (100,000 VND)", Input = "Same plan, price 150,000 VND, expected version 1",
        Return = "Version 2 created; version 1 superseded at the new start", Exception = "None")]
    public async Task FN015_01_UTCID08_PriceChangeCreatesNextVersion()
    {
        var first = _store.Versions.Single();

        await Update(Config(150_000m, features: [], expected: first.PlanVersionId));

        var second = _store.Versions.Single(v => v.VersionNo == 2);
        Assert.Equal(150_000m, second.PriceAmount);
        Assert.Equal(second.EffectiveFrom, first.EffectiveTo);
    }

    [Fact, UnitCase("FN-015-01", "UTCID09", "N", Pre = "Plan at version 1 (100,000 VND, no feature)", Input = "Same price, period and features",
        Return = "No new version; metadata saved", Exception = "None")]
    public async Task FN015_01_UTCID09_UnchangedConfigurationKeepsVersion()
    {
        await Update(Config(100_000m, features: [], expected: Current));

        Assert.Single(_store.Versions);
        Assert.DoesNotContain(_store.Added, a => a is PlanVersion);
    }

    [Fact, UnitCase("FN-015-01", "UTCID10", "N", Pre = "Enabled provider with an enabled CHAT model", Input = "AI_ACCESS plan with model openai/gpt",
        Return = "Version stores the AI model policy", Exception = "None")]
    public async Task FN015_01_UTCID10_AiPlanStoresModels()
    {
        AiCatalog();

        await Create(Config(features: [Ai()], models: [new("openai", "gpt")]), _ai);

        var version = _store.Plans.Single(p => p.Code == "NEW_PLAN").Versions.Single();
        Assert.Equal(new PlanAiModel("openai", "gpt"), Assert.Single(version.AiModels()!));
    }

    [Fact, UnitCase("FN-015-01", "UTCID12", "A", Pre = "Plan id does not exist", Input = "Update unknown plan",
        Return = "Nothing saved", Exception = "NotFoundException")]
    public async Task FN015_01_UTCID12_UnknownPlanIsNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Update(Config(features: []), Guid.NewGuid()));
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-015-01", "UTCID13", "A", Pre = "Plan at version 1", Input = "Configuration edited from a stale version id",
        Return = "No new version", Exception = "ConflictException (reload before editing)")]
    public async Task FN015_01_UTCID13_StaleVersionIsRejected()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Update(Config(150_000m, features: [], expected: Guid.NewGuid())));
        Assert.Single(_store.Versions);
    }

    [Fact, UnitCase("FN-015-01", "UTCID14", "A", Pre = "Plan at version 1 billed YEARLY", Input = "Same plan billed MONTHLY",
        Return = "No new version", Exception = "ApplicationValidationException (billing period cannot change)")]
    public async Task FN015_01_UTCID14_BillingPeriodCannotChange()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Update(Config(100_000m, BillingPeriod.MONTHLY, features: [], expected: Current)));
        Assert.Single(_store.Versions);
    }

    [Fact, UnitCase("FN-015-01", "UTCID15", "A", Pre = "Version 1 started 10 days ago", Input = "New price effective 20 days ago",
        Return = "No overlapping version", Exception = "ConflictException (must start after the latest configuration)")]
    public async Task FN015_01_UTCID15_OverlappingStartIsRejected()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Update(Config(150_000m, from: TestData.Now.AddDays(-20), features: [], expected: Current)));
        Assert.Single(_store.Versions);
    }

    [Fact, UnitCase("FN-015-01", "UTCID16", "A", Pre = "No plan with code NEW_PLAN", Input = "VOTING selected twice",
        Return = "No plan stored", Exception = "ApplicationValidationException (feature selected once)")]
    public async Task FN015_01_UTCID16_DuplicateFeatureIsRejected()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Config(features: [new("VOTING", []), new("VOTING", [])])));
        Assert.DoesNotContain(_store.Plans, p => p.Code == "NEW_PLAN");
    }

    [Fact, UnitCase("FN-015-01", "UTCID17", "A", Pre = "No plan with code NEW_PLAN", Input = "Feature code NOT_A_FEATURE",
        Return = "No plan stored", Exception = "ApplicationValidationException (implemented feature only)")]
    public async Task FN015_01_UTCID17_UnknownFeatureIsRejected()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Config(features: [new("NOT_A_FEATURE", [])])));
        Assert.DoesNotContain(_store.Plans, p => p.Code == "NEW_PLAN");
    }

    [Fact, UnitCase("FN-015-01", "UTCID18", "A", Pre = "AI_ACCESS requires AI_QUESTIONS_PER_MEMBER_MONTH", Input = "AI_ACCESS without its required quota",
        Return = "No plan stored", Exception = "ApplicationValidationException (required quota missing)")]
    public async Task FN015_01_UTCID18_RequiredQuotaIsMissing()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Config(features: [new("AI_ACCESS", [])]), _ai));
        Assert.DoesNotContain(_store.Plans, p => p.Code == "NEW_PLAN");
    }

    [Fact, UnitCase("FN-015-01", "UTCID19", "A", Pre = "No plan with code NEW_PLAN", Input = "EVENTS_PER_MONTH limit 2.5",
        Return = "No plan stored", Exception = "ApplicationValidationException (non-negative whole limits)")]
    public async Task FN015_01_UTCID19_FractionalLimitIsRejected()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Config(features: [new("EVENT_CREATION", [new("EVENTS_PER_MONTH", 2.5m)])])));
        Assert.DoesNotContain(_store.Plans, p => p.Code == "NEW_PLAN");
    }

    [Fact, UnitCase("FN-015-01", "UTCID20", "A", Pre = "AI_ACCESS selected", Input = "AI plan without any AI model",
        Return = "No plan stored", Exception = "ApplicationValidationException (select AI models)")]
    public async Task FN015_01_UTCID20_AiPlanNeedsModels()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Config(features: [Ai()]), _ai));
        Assert.DoesNotContain(_store.Plans, p => p.Code == "NEW_PLAN");
    }

    [Fact, UnitCase("FN-015-01", "UTCID21", "A", Pre = "AI administration client is not configured", Input = "AI plan with model openai/gpt",
        Return = "No plan stored", Exception = "AiAdministrationFailure 503 AI_ADMIN_NOT_CONFIGURED")]
    public async Task FN015_01_UTCID21_AiAdministrationMissing()
    {
        var error = await Assert.ThrowsAsync<AiAdministrationFailure>(() => Create(Config(features: [Ai()], models: [new("openai", "gpt")])));

        Assert.Equal((503, "AI_ADMIN_NOT_CONFIGURED"), (error.Status, error.Code));
        Assert.DoesNotContain(_store.Plans, p => p.Code == "NEW_PLAN");
    }

    [Fact, UnitCase("FN-015-01", "UTCID22", "A", Pre = "Provider has only an EMBEDDING model", Input = "AI plan with model openai/gpt",
        Return = "No plan stored", Exception = "ApplicationValidationException (needs an enabled CHAT model)")]
    public async Task FN015_01_UTCID22_AiPlanNeedsChatModel()
    {
        AiCatalog("EMBEDDING");

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Config(features: [Ai()], models: [new("openai", "gpt")]), _ai));
        Assert.DoesNotContain(_store.Plans, p => p.Code == "NEW_PLAN");
    }

    [Fact, UnitCase("FN-015-01", "UTCID24", "B", Pre = "Price limit is 1,000–50,000,000 VND", Input = "Price 50,000,000 then 50,000,001 VND",
        Return = "50,000,000 stored; 50,000,001 rejected", Exception = "ApplicationValidationException PLAN_PRICE_OUT_OF_RANGE")]
    public async Task FN015_01_UTCID24_PriceUpperBoundary()
    {
        await Create(Config(50_000_000m));
        Assert.Equal(50_000_000m, _store.Plans.Single(p => p.Code == "NEW_PLAN").Versions.Single().PriceAmount);

        _store.Plans.RemoveAll(p => p.Code == "NEW_PLAN");
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Config(50_000_001m)));
    }
}
