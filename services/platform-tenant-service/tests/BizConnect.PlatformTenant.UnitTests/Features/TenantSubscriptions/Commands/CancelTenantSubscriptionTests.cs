using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.CancelTenantSubscription;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSubscriptions.Commands;

// FN-016-03 Reconcile, activate immediately or cancel a term
public sealed class CancelTenantSubscriptionTests
{
    private readonly TenantSubscriptionsWorld _w = new();

    private Task<SubscriptionResponse> Cancel(Guid id) =>
        new CancelTenantSubscriptionCommandHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, id), default);

    [Fact, UnitCase("FN-016-03", "UTCID05", "N", Pre = "Unpaid renewal and matching immutable invoice request", Input = "Cancel purchase",
        Return = "Billing cancellation acknowledged; Platform cancellation committed", Exception = "None")]
    public async Task FN016_03_UTCID05_CancelsBillingBeforeCommittingUnpaidTerm()
    {
        var pending = _w.Store.Pending();

        var result = await Cancel(pending.SubscriptionId);

        Assert.Equal(TenantSubscriptionStatus.CANCELLED, result.Status);
        Assert.Equal(pending.SubscriptionId, Assert.Single(_w.Store.CancellationCalls).Source.SubscriptionId);
        Assert.Equal(1, _w.Store.Saves);
    }
}
