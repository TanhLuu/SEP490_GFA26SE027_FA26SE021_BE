namespace BizConnect.BillingPayment.Application.Features.TenantLifecycle;

/// <param name="PendingInvoices">Issued invoices of the association not paid or voided yet, whoever pays them.</param>
public sealed record TenantLifecycleFacts(int PendingInvoices);

public interface ITenantLifecycleStore
{
    Task<int> PendingInvoicesAsync(Guid tenant, CancellationToken ct);
}
