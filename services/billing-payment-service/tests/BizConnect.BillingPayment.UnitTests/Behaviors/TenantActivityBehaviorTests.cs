using BizConnect.BillingPayment.Application.Behaviors;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using Activate = BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Activate.ActivateCommand;
using GetConfiguration = BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.Get.GetQuery;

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

    [Fact, UnitCase("FN-051-02", "UTCID07", "N", Pre = "Association admin", Input = "activate a receiving account (association change)",
        Return = "Association activity checked before the handler runs")]
    public async Task FN051_02_UTCID07_ChangesCheckAssociationIsActive()
    {
        var behavior = new TenantActivityBehavior<Activate, TenantConfigurationView>(Who.Actor(Who.Association(_tenant)), _guard);

        await behavior.Handle(new Activate(_tenant, Guid.NewGuid(), true), () => Task.FromResult<TenantConfigurationView>(null!), default);

        Assert.Equal(_tenant, _guard.Checked);
    }

    [Fact, UnitCase("FN-051-02", "UTCID08", "N", Pre = "Association admin", Input = "view a receiving account (read only)", Return = "Passed through without activity check")]
    public async Task FN051_02_UTCID08_ReadsAreNotChecked()
    {
        var behavior = new TenantActivityBehavior<GetConfiguration, TenantConfigurationView>(Who.Actor(Who.Association(_tenant)), _guard);

        await behavior.Handle(new GetConfiguration(_tenant, Guid.NewGuid()), () => Task.FromResult<TenantConfigurationView>(null!), default);

        Assert.Null(_guard.Checked);
    }
}
