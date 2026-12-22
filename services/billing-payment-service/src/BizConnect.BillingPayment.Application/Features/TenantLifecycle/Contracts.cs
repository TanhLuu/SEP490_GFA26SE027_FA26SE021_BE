using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.TenantLifecycle;

/// <param name="PendingInvoices">Issued invoices of the association not paid or voided yet, whoever pays them.</param>
/// <param name="UnreconciledPayments">Payments received that no invoice accounts for.</param>
public sealed record TenantLifecycleFacts(int PendingInvoices, int UnreconciledPayments);

/// <summary>Money the provider confirmed after its invoice could no longer take it, for example a late bank transfer.</summary>
public sealed record UnreconciledPayment(Guid PaymentIntentId, Guid InvoiceId, string InvoiceNumber, InvoiceSourceType SourceType, InvoiceStatus InvoiceStatus,
    decimal ReceivedAmount, string? ProviderReference, DateTimeOffset? ObservedAt);

public sealed record ReconcilePaymentRequest(string? Note);

public interface ITenantLifecycleStore
{
    Task<int> PendingInvoicesAsync(Guid tenant, CancellationToken ct);
    Task<int> CountUnreconciledAsync(Guid tenant, CancellationToken ct);
    /// <summary>Oldest first, at most 200.</summary>
    Task<IReadOnlyList<UnreconciledPayment>> UnreconciledAsync(Guid tenant, CancellationToken ct);
    Task<T> InInvoiceLockAsync<T>(Guid invoice, Func<Task<T>> operation, CancellationToken ct);
    void Add(InvoiceStatusHistory history);
    Task SaveAsync(CancellationToken ct);
}

/// <summary>A payment is reconciled by a history row on its invoice that keeps the status and names the payment.</summary>
public static class PaymentReconciliation
{
    public const int NoteMaxLength = 500;
    public const string Prefix = "Đã đối soát khoản tiền ngoài hóa đơn";
    public static string Reason(Guid intent, string note) => $"{Prefix} [{intent:D}]: {note}";
}
