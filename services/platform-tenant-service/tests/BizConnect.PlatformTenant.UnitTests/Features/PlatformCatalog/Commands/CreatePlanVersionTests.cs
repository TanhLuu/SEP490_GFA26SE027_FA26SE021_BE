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
}
