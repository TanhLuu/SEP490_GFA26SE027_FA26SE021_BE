using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;

/// <summary>
/// The Association Admin stops new payments into the approved account, at the configuration version last read.
/// A request waiting for review is not touched.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DeactivatePayoutAccountCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly PayoutStore _store = new();

    private Task<PayoutSetupView> Deactivate(Guid? expected, BillingIdentity? who = null) =>
        new DeactivatePayoutAccountCommandHandler(new PayoutAccountActions(Who.Actor(who ?? Who.Association(_tenant))), _store, new FixedClock())
            .Handle(new DeactivatePayoutAccountCommand(_tenant, expected), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task StopsTheApprovedAccount()
    {
        var active = Make.Account(_tenant, "MERCHANT-T1");
        var version = active.Version;
        _store.Add(active);

        var view = await Deactivate(version);

        Assert.Equal(ActiveStatus.INACTIVE, active.Status);
        Assert.NotEqual(version, active.Version);
        Assert.Equal(ActiveStatus.INACTIVE, view.Current!.Status);
        Assert.Equal(1, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionIsRejected()
    {
        var active = Make.Account(_tenant, "MERCHANT-T1");
        _store.Add(active);

        await Expect.Failure(() => Deactivate(Guid.NewGuid()), "MERCHANT_CONFIGURATION_CHANGED");

        Assert.Equal(ActiveStatus.ACTIVE, active.Status);
        Assert.Equal(0, _store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AdminOfAnotherAssociationIsRejected()
    {
        var active = Make.Account(_tenant, "MERCHANT-T1");
        _store.Add(active);

        await Expect.Failure(() => Deactivate(active.Version, Who.Association(Guid.NewGuid())), "TENANT_ADMINISTRATION_FORBIDDEN");

        Assert.Equal(ActiveStatus.ACTIVE, active.Status);
    }
}
