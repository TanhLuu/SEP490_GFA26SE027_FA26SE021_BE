using BizConnect.BillingPayment.Domain.Entities;

namespace BizConnect.BillingPayment.Application.Features.Payments;
/// <summary>Checks current owner-service state before a new payment. Never gates settlement of an earlier payment.</summary>
public interface IPaymentActivityGuard
{
    Task EnsureAsync(Invoice invoice, CancellationToken ct);
}

public interface ITenantActivityGuard
{
    Task EnsureTenantAsync(Guid tenantId, CancellationToken ct);
}
