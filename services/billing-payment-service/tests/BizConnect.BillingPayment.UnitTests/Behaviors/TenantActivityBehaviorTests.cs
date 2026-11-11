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

}
