using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
namespace BizConnect.BillingPayment.Testing;
// Controlled fixture state; real activity HTTP and JWT validation have their own focused tests.
public sealed class ActivePaymentActivity : IPaymentActivityGuard, ITenantActivityGuard
{
    public Task EnsureAsync(Invoice invoice, CancellationToken ct) => Task.CompletedTask;
    public Task EnsureTenantAsync(Guid tenantId, CancellationToken ct) => Task.CompletedTask;
}
