using BizConnect.BillingPayment.Application.Behaviors;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.SavePayoutAccount;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetPayoutAccount;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Behaviors;

// FN-051-02 Activate, deactivate and view receiving status
public sealed class TenantActivityBehaviorTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly SuspendedTenants _guard = new();

    private sealed class SuspendedTenants : ITenantActivityGuard
    {
        public Guid? Checked;
        public Task EnsureTenantAsync(Guid tenantId, CancellationToken ct) { Checked = tenantId; return Task.CompletedTask; }
    }

    [Fact, UnitCase("FN-051-02", "UTCID07", "N", Pre = "Association admin", Input = "save the association payout account (association change)",
        Return = "Association activity checked before the handler runs")]
    public async Task FN051_02_UTCID07_ChangesCheckAssociationIsActive()
    {
        var behavior = new TenantActivityBehavior<SavePayoutAccountCommand, PayoutAccountView>(Who.Actor(Who.Association(_tenant)), _guard);

        await behavior.Handle(new SavePayoutAccountCommand(_tenant, new PayoutAccountInput()), () => Task.FromResult<PayoutAccountView>(null!), default);

        Assert.Equal(_tenant, _guard.Checked);
    }

    [Fact, UnitCase("FN-051-02", "UTCID08", "N", Pre = "Association admin", Input = "view the payout account (read only)", Return = "Passed through without activity check")]
    public async Task FN051_02_UTCID08_ReadsAreNotChecked()
    {
        var behavior = new TenantActivityBehavior<GetPayoutAccountQuery, PayoutAccountView>(Who.Actor(Who.Association(_tenant)), _guard);

        await behavior.Handle(new GetPayoutAccountQuery(_tenant), () => Task.FromResult<PayoutAccountView>(null!), default);

        Assert.Null(_guard.Checked);
    }
}
