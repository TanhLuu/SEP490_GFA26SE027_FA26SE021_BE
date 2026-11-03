using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Activate;
using BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Create;
using BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Deactivate;
using BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.Get;
using BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.List;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.ChargeRules;

// FN-051-03 Configure membership and event fee prices (new)
public sealed class ChargeRuleTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _package = Guid.NewGuid();
    private readonly ChargeRuleStore _store = new();
    private readonly FixedClock _clock = new();

    private ChargeRuleActions Rules => new(_store);
    private BillingActor Admin(Guid? tenant = null) => Who.Actor(Who.Association(tenant ?? _tenant));

    private Task<ChargeRuleView> Create(decimal amount = 500000m, DateTimeOffset? from = null, DateTimeOffset? to = null, Guid? tenant = null) =>
        new CreateCommandHandler(Rules, _store, Admin(tenant), _clock).Handle(new CreateCommand(new ChargeRuleCreate
        {
            TenantId = _tenant, ChargeType = ChargeType.MEMBERSHIP_FEE, SourceRefId = _package, Amount = amount, BillingCycle = BillingCycle.YEARLY,
            EffectiveFrom = from ?? TestData.T0, EffectiveTo = to
        }), default);

    [Fact, UnitCase("FN-051-03", "UTCID01", "N", Pre = "Association admin; package has no price yet", Input = "membership fee 500,000/year from T0", Return = "Price ACTIVE")]
    public async Task FN051_03_UTCID01_CreatesPrice()
    {
        var rule = await Create();

        Assert.Equal(ActiveStatus.ACTIVE, rule.Status);
        Assert.Single(_store.Rules);
    }

    [Fact, UnitCase("FN-051-03", "UTCID02", "A", Pre = "An ACTIVE price already covers the period", Input = "second price from T0", Return = "Not saved",
        Exception = "BillingException 409 ACTIVE_CHARGE_PERIOD_OVERLAP")]
    public async Task FN051_03_UTCID02_PeriodsCannotOverlap()
    {
        _store.Rules.Add(Make.Rule(_tenant, ChargeType.MEMBERSHIP_FEE, _package));

        await Expect.Failure(() => Create(), "ACTIVE_CHARGE_PERIOD_OVERLAP");
        Assert.Single(_store.Rules);
    }

    [Fact, UnitCase("FN-051-03", "UTCID03", "N", Pre = "Current price ends at T0", Input = "new price starting at T0", Return = "Saved (periods touch, do not overlap)")]
    public async Task FN051_03_UTCID03_NextPeriodCanStartWhenPreviousEnds()
    {
        _store.Rules.Add(Make.Rule(_tenant, ChargeType.MEMBERSHIP_FEE, _package, to: TestData.T0));

        await Create(from: TestData.T0);

        Assert.Equal(2, _store.Rules.Count);
    }

    [Fact, UnitCase("FN-051-03", "UTCID04", "A", Pre = "Admin of another association", Input = "create a price for T1", Return = "Not saved", Exception = "BillingException 403 TENANT_ADMINISTRATION_FORBIDDEN")]
    public Task FN051_03_UTCID04_OnlyOwnAssociation() =>
        Expect.Failure(() => new CreateCommandHandler(Rules, _store, Admin(Guid.NewGuid()), _clock).Handle(new CreateCommand(new ChargeRuleCreate
        {
            TenantId = _tenant, ChargeType = ChargeType.MEMBERSHIP_FEE, SourceRefId = _package, Amount = 500000m, BillingCycle = BillingCycle.YEARLY, EffectiveFrom = TestData.T0
        }), default), "TENANT_ADMINISTRATION_FORBIDDEN");

    [Fact, UnitCase("FN-051-03", "UTCID05", "B", Pre = "Minimum payable amount 1,000 VND", Input = "amount 999", Return = "Not saved", Exception = "BillingException 400 INVALID_AMOUNT")]
    public Task FN051_03_UTCID05_AmountBelowMinimum() => Expect.Failure(() => Create(999m), "INVALID_AMOUNT");

    [Fact, UnitCase("FN-051-03", "UTCID06", "A", Pre = "Association admin", Input = "end date before start date", Return = "Not saved", Exception = "BillingException 400 INVALID_EFFECTIVE_PERIOD")]
    public Task FN051_03_UTCID06_EndBeforeStart() => Expect.Failure(() => Create(to: TestData.T0.AddDays(-1)), "INVALID_EFFECTIVE_PERIOD");

    [Fact, UnitCase("FN-051-03", "UTCID07", "N", Pre = "ACTIVE price", Input = "deactivate", Return = "INACTIVE")]
    public async Task FN051_03_UTCID07_Deactivates()
    {
        var rule = Make.Rule(_tenant, ChargeType.MEMBERSHIP_FEE, _package);
        _store.Rules.Add(rule);

        var view = await new DeactivateCommandHandler(Rules, _store, Admin(), _clock).Handle(new DeactivateCommand(_tenant, rule.ChargeRuleId, false), default);

        Assert.Equal(ActiveStatus.INACTIVE, view.Status);
    }

    [Fact, UnitCase("FN-051-03", "UTCID08", "A", Pre = "INACTIVE price that ended yesterday", Input = "activate", Return = "Unchanged", Exception = "BillingException 409 HISTORICAL_RULE_IMMUTABLE")]
    public async Task FN051_03_UTCID08_EndedPriceCannotBeReactivated()
    {
        var rule = Make.Rule(_tenant, ChargeType.MEMBERSHIP_FEE, _package, to: TestData.T0.AddDays(-1), status: ActiveStatus.INACTIVE);
        _store.Rules.Add(rule);

        await Expect.Failure(() => new ActivateCommandHandler(Rules, _store, Admin(), _clock).Handle(new ActivateCommand(_tenant, rule.ChargeRuleId, true), default),
            "HISTORICAL_RULE_IMMUTABLE");
    }

    [Fact, UnitCase("FN-051-03", "UTCID11", "N", Pre = "INACTIVE price still in its period; no other active price", Input = "activate", Return = "ACTIVE")]
    public async Task FN051_03_UTCID11_ReactivatesCurrentPrice()
    {
        var rule = Make.Rule(_tenant, ChargeType.MEMBERSHIP_FEE, _package, status: ActiveStatus.INACTIVE);
        _store.Rules.Add(rule);

        var view = await new ActivateCommandHandler(Rules, _store, Admin(), _clock).Handle(new ActivateCommand(_tenant, rule.ChargeRuleId, true), default);

        Assert.Equal(ActiveStatus.ACTIVE, view.Status);
    }

    [Fact, UnitCase("FN-051-03", "UTCID09", "N", Pre = "Association has 2 prices", Input = "list prices", Return = "2 prices")]
    public async Task FN051_03_UTCID09_ListsPrices()
    {
        _store.Rules.Add(Make.Rule(_tenant, ChargeType.MEMBERSHIP_FEE, _package));
        _store.Rules.Add(Make.Rule(_tenant, ChargeType.EVENT_FEE, Guid.NewGuid()));

        var page = await new ListQueryHandler(_store, Admin()).Handle(new ListQuery(_tenant, null, null, null, null, 1, 20), default);

        Assert.Equal(2, page.Total);
    }

    [Fact, UnitCase("FN-051-03", "UTCID10", "A", Pre = "Association admin", Input = "open unknown price", Return = "No data", Exception = "BillingException 404 CHARGE_RULE_NOT_FOUND")]
    public Task FN051_03_UTCID10_UnknownPrice() =>
        Expect.Failure(() => new GetQueryHandler(Rules, Admin()).Handle(new GetQuery(_tenant, Guid.NewGuid()), default), "CHARGE_RULE_NOT_FOUND");
}
