using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreatePlan;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands.CreatePlan;

/// <summary>
/// Validate quota codes and the minimum payment amount before inserting a plan.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreatePlanCommandHandlerTests
{
    private readonly FakeCatalog _store = new();
    private readonly FakeTenantStore _tenant = new();
    private readonly FakeAiAdministration _ai = new();
    private readonly TestClock _clock = new();
    private PlatformCatalogActions Actions() => new(_store, _store, _store, _store, _tenant, _clock, new TenantOperationsActions(_tenant));

    private Task<PlatformPlanResponse> Create(string code = "NEW_PLAN", PlanConfigurationRequest? configuration = null) =>
        new CreatePlanCommandHandler(_store, _store, _clock, Actions()).Handle(new(new(code, "New plan", null, CatalogStatus.ACTIVE, configuration)), default);
    private static PlanConfigurationRequest AiConfiguration() => new(120_000,BillingPeriod.YEARLY,null,null,[new("AI_ACCESS",ImplementedCatalog.Definition.Quotas.Where(q => q.FeatureCode=="AI_ACCESS" && q.Required).Select(q => new PlanConfigurationQuotaRequest(q.Code,10)).ToArray())]);

    [Fact]
    public async Task CreatesPlanMetadata()
    {
        var result = await Create();

        Assert.Equal(("NEW_PLAN", "New plan"), (result.Code, result.Name));
        Assert.Equal(result.PlanId, Assert.Single(_store.Added.OfType<PlatformPlan>()).PlanId);
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task DuplicateCodeIsNotInserted()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Create(_store.Plans[0].Code));
        Assert.Empty(_store.Added);
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task CreatesAiPlanWithoutDependingOnTheModelCatalog()
    {
        await Create(configuration: AiConfiguration());
        Assert.Single(_store.Added.OfType<PlanVersion>());
        Assert.Empty(_ai.Calls);
    }

    [Fact]
    public async Task RejectsAQuotaOutsideTheCatalog()
    {
        var configuration = AiConfiguration();
        var access = configuration.Features.Single();
        configuration = configuration with { Features = [access with { Quotas = [.. access.Quotas, new("NOT_A_CATALOG_QUOTA", 2)] }] };
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(configuration: configuration));
        Assert.Empty(_store.Added);
    }

    [Fact]
    public async Task RejectsPriceBelowPaymentMinimum()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(configuration: new(999, BillingPeriod.YEARLY, null, null, [])));
        Assert.Empty(_store.Added);
    }
}
