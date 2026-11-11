using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.ValueObjects;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreatePlan;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands;

// FN-015-01 Create and update platform packages
public sealed class CreatePlanTests
{
    private readonly FakeCatalog _store = new();
    private readonly FakeTenantStore _tenant = new();
    private readonly FakeAiAdministration _ai = new();
    private readonly TestClock _clock = new();
    private PlatformCatalogActions Actions() => new(_store, _store, _store, _store, _tenant, _clock, new TenantOperationsActions(_tenant));

    private Task<PlatformPlanResponse> Create(string code = "NEW_PLAN", PlanConfigurationRequest? configuration = null) =>
        new CreatePlanCommandHandler(_store, _store, _clock, Actions(), _ai).Handle(new(new(code, "New plan", null, CatalogStatus.ACTIVE, configuration)), default);
    private PlanConfigurationRequest AiConfiguration(IReadOnlyList<PlanAiModel>? models) => new(120_000,BillingPeriod.YEARLY,null,null,[new("AI_ACCESS",ImplementedCatalog.Definition.Quotas.Where(q => q.FeatureCode=="AI_ACCESS" && q.Required).Select(q => new PlanConfigurationQuotaRequest(q.Code,10)).ToArray())],AiModels:models);

    [Fact, UnitCase("FN-015-01", "UTCID01", "N", Pre = "SA manages platform plans", Input = "Unique plan code and name",
        Return = "Plan stored and mapped", Exception = "None")]
    public async Task FN015_01_UTCID01_CreatesPlanMetadata()
    {
        var result = await Create();

        Assert.Equal(("NEW_PLAN", "New plan"), (result.Code, result.Name));
        Assert.Equal(result.PlanId, Assert.Single(_store.Added.OfType<PlatformPlan>()).PlanId);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-015-01", "UTCID11", "A", Pre = "Plan code already exists", Input = "Duplicate plan",
        Return = "No insert", Exception = "ConflictException")]
    public async Task FN015_01_UTCID11_DuplicateCodeIsNotInserted()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Create(_store.Plans[0].Code));
        Assert.Empty(_store.Added);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-015-01", "UTCID23", "B", Pre = "Minimum payable plan price is 1,000 VND", Input = "Plan price 999 VND; minimum 1000",
        Return = "No plan/version insert", Exception = "ApplicationValidationException")]
    public async Task FN015_01_UTCID23_RejectsPriceBelowPaymentMinimum()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(configuration: new(999, BillingPeriod.YEARLY, null, null, [])));
        Assert.Empty(_store.Added);
    }
}
