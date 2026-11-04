using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Commands.CreatePlanVersion;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Commands;

// FN-015-02 Create price and benefits version
public sealed class CreatePlanVersionTests
{
    private readonly FakeCatalog _store = new();
    private readonly FakeAiAdministration _ai = new();
    private readonly TestClock _clock = new();
    private CreatePlanVersionRequest Request() => new() { VersionNo = 0, PriceAmount = 120_000, BillingPeriod = BillingPeriod.YEARLY, EffectiveFrom = TestData.Now };

    private Task<PlanVersionResponse> Create(CreatePlanVersionRequest? request = null) =>
        new CreatePlanVersionCommandHandler(_store, _store, _store, _store, _clock, _ai).Handle(new(_store.Plans[0].PlanId, request ?? Request()), default);

    [Fact, UnitCase("FN-015-02", "UTCID02", "N", Pre = "Valid stored state", Input = "VersionNo omitted, later effective date",
        Return = "Next version assigned; predecessor closed without repricing", Exception = "None")]
    public async Task FN015_02_UTCID02_NumbersSuccessorAndClosesPredecessor()
    {
        var prior = _store.Versions.Single();

        var result = await Create();

        Assert.Equal((2, 120_000m), (result.VersionNo, result.PriceAmount));
        Assert.Equal(_clock.Now, prior.EffectiveTo);
        Assert.Equal(100_000m, prior.PriceAmount);
        Assert.Single(_store.Added.OfType<PlanVersion>());
    }

    [Fact, UnitCase("FN-015-02", "UTCID03", "A", Pre = "Version 1 already exists", Input = "Explicit version 1",
        Return = "No snapshot inserted", Exception = "ConflictException")]
    public async Task FN015_02_UTCID03_RejectsDuplicateVersionNumber()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Create(Request()with { VersionNo = 1 }));
        Assert.Empty(_store.Added);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-015-02", "UTCID04", "A", Pre = "Valid stored state", Input = "Unknown feature id",
        Return = "No invalid snapshot", Exception = "NotFoundException")]
    public async Task FN015_02_UTCID04_MissingFeatureReferenceIsNotSaved()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Create(Request()with { Features = [new(Guid.NewGuid())] }));
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-015-02", "UTCID05", "A", Pre = "Existing package has YEARLY period", Input = "MONTHLY successor",
        Return = "No save", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID05_EstablishedBillingPeriodCannotChange()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Request()with { BillingPeriod = BillingPeriod.MONTHLY }));
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-015-02", "UTCID06", "A", Pre = "Valid stored state", Input = "Successor starts at predecessor start",
        Return = "History retained", Exception = "ConflictException")]
    public async Task FN015_02_UTCID06_OverlappingHistoryIsNotReordered()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Create(Request()with { EffectiveFrom = _store.Versions.Single().EffectiveFrom }));
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-015-02", "UTCID07", "A", Pre = "Valid stored state", Input = "Features not sent (null)", Return = "No snapshot", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID07_FeatureListIsRequired()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Request() with { Features = null! }));
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-015-02", "UTCID08", "A", Pre = "Valid stored state", Input = "Billing period not sent", Return = "No snapshot", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID08_BillingPeriodIsRequired()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Request() with { BillingPeriod = null }));
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-015-02", "UTCID09", "B", Pre = "Valid stored state", Input = "VersionNo -1", Return = "No snapshot", Exception = "ApplicationValidationException")]
    public Task FN015_02_UTCID09_NegativeVersionNumberIsRejected() =>
        Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Request() with { VersionNo = -1 }));

    [Fact, UnitCase("FN-015-02", "UTCID10", "B", Pre = "Price range 1,000 to 50,000,000 VND", Input = "Price 999", Return = "No snapshot", Exception = "ApplicationValidationException PLAN_PRICE_OUT_OF_RANGE")]
    public async Task FN015_02_UTCID10_PriceBelowMinimumIsRejected()
    {
        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Request() with { PriceAmount = 999 }));
        Assert.Equal("PLAN_PRICE_OUT_OF_RANGE", error.Code);
    }

    [Fact, UnitCase("FN-015-02", "UTCID11", "B", Pre = "Price range 1,000 to 50,000,000 VND", Input = "Price 1,000", Return = "Version 2 created at 1,000", Exception = "None")]
    public async Task FN015_02_UTCID11_MinimumPriceIsAccepted() => Assert.Equal(1_000m, (await Create(Request() with { PriceAmount = 1_000 })).PriceAmount);

    [Fact, UnitCase("FN-015-02", "UTCID12", "B", Pre = "Price range 1,000 to 50,000,000 VND", Input = "Price 50,000,001", Return = "No snapshot", Exception = "ApplicationValidationException PLAN_PRICE_OUT_OF_RANGE")]
    public async Task FN015_02_UTCID12_PriceAboveMaximumIsRejected()
    {
        var error = await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Request() with { PriceAmount = 50_000_001 }));
        Assert.Equal("PLAN_PRICE_OUT_OF_RANGE", error.Code);
    }

    [Fact, UnitCase("FN-015-02", "UTCID13", "N", Pre = "Version 1 exists", Input = "Explicit version 5, later effective date", Return = "Version 5 created as requested", Exception = "None")]
    public async Task FN015_02_UTCID13_ExplicitVersionNumberIsKept() => Assert.Equal(5, (await Create(Request() with { VersionNo = 5 })).VersionNo);

    [Fact, UnitCase("FN-015-02", "UTCID14", "A", Pre = "Valid stored state", Input = "Unknown plan id", Return = "No snapshot", Exception = "NotFoundException")]
    public async Task FN015_02_UTCID14_UnknownPlan()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => new CreatePlanVersionCommandHandler(_store, _store, _store, _store, _clock, _ai).Handle(new(Guid.NewGuid(), Request()), default));
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-015-02", "UTCID15", "A", Pre = "Valid stored state", Input = "Unknown quota id", Return = "No snapshot", Exception = "NotFoundException")]
    public async Task FN015_02_UTCID15_UnknownQuota()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Create(Request() with { Quotas = [new(Guid.NewGuid(), 10)] }));
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-015-02", "UTCID16", "A", Pre = "Feature exists but is INACTIVE", Input = "Version including that feature", Return = "No snapshot", Exception = "ApplicationValidationException")]
    public async Task FN015_02_UTCID16_InactiveFeatureCannotBeSold()
    {
        var spec = ImplementedCatalog.Definition.Features[0];
        var inactive = BizConnect.PlatformTenant.Domain.Rules.FeatureDefinitionRules.Create(spec.Code, spec.Name, spec.Description, CatalogStatus.INACTIVE);
        _store.Features.Add(inactive);

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Request() with { Features = [new(inactive.FeatureId)] }));
        Assert.Empty(_store.Added);
    }

    [Fact, UnitCase("FN-015-02", "UTCID17", "B", Pre = "Valid stored state", Input = "Quota limit -1", Return = "No snapshot", Exception = "ApplicationValidationException")]
    public Task FN015_02_UTCID17_NegativeLimitIsRejected() =>
        Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Request() with { Quotas = [new(_store.Quotas[0].QuotaId, -1)] }));

    [Fact, UnitCase("FN-015-02", "UTCID18", "A", Pre = "Valid stored state", Input = "Quota limit 2.5", Return = "No snapshot", Exception = "ApplicationValidationException")]
    public Task FN015_02_UTCID18_FractionalLimitIsRejected() =>
        Assert.ThrowsAsync<ApplicationValidationException>(() => Create(Request() with { Quotas = [new(_store.Quotas[0].QuotaId, 2.5m)] }));
}
