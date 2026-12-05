using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.EventFeeRefunds;

/// <summary>The association's statement that it paid the fee back outside BizConnect (no money is moved).</summary>
public sealed record ExternalRefundView(Guid EventFeeRefundId, decimal Amount, DateOnly RefundedOn, string? Note, Guid ConfirmedBy, DateTimeOffset ConfirmedAt);

/// <summary>Payment state of one event registration, for the registrations of a cancelled paid event.</summary>
public sealed record EventFeePaymentView(Guid RegistrationId, Guid InvoiceId, string InvoiceNumber, InvoiceStatus Status, decimal PaidAmount, ExternalRefundView? Refund);

/// <summary>One refund statement of an invoice, confirmed or withdrawn (with who withdrew it, when and why).</summary>
public sealed record EventFeeRefundHistoryView(Guid EventFeeRefundId, decimal Amount, DateOnly RefundedOn, string? Note, ExternalRefundStatus Status, Guid ConfirmedBy, DateTimeOffset ConfirmedAt, Guid? RevokedBy, DateTimeOffset? RevokedAt, string? RevokeReason);

public sealed record EventFeeRefundRequest(Guid TenantId, Guid RegistrationId, Guid AccountId, DateOnly RefundedOn, string? Note);
public sealed record EventFeeRefundRevokeRequest(Guid TenantId, Guid RegistrationId, Guid AccountId, Guid EventFeeRefundId, string Reason);
public sealed record EventFeePaymentsRequest(Guid TenantId, IReadOnlyList<Guid> RegistrationIds);
public sealed record EventFeeRefundHistoryRequest(Guid TenantId, Guid RegistrationId);

public interface IEventFeeRefundStore
{
    /// <summary>Confirmed statements of the given invoices (revoked ones are history only).</summary>
    Task<IReadOnlyList<EventFeeRefund>> ConfirmedAsync(IReadOnlyCollection<Guid> invoices, CancellationToken ct);
    Task<EventFeeRefund?> ConfirmedForUpdateAsync(Guid invoice, CancellationToken ct);
    /// <summary>Every statement of the invoice, confirmed and withdrawn, newest first.</summary>
    Task<IReadOnlyList<EventFeeRefund>> HistoryAsync(Guid invoice, CancellationToken ct);
    Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct);
    Task<T> InInvoiceLockAsync<T>(Guid invoice, Func<Task<T>> operation, CancellationToken ct);
    void Add(EventFeeRefund refund);
    Task SaveAsync(CancellationToken ct);
}

public static class EventFeeRefundRules
{
    public const int NoteMaxLength = 500;

    public static ExternalRefundView View(EventFeeRefund refund) => new(refund.EventFeeRefundId, refund.Amount, refund.RefundedOn, refund.Note, refund.ConfirmedBy, refund.ConfirmedAt);
    public static EventFeeRefundHistoryView History(EventFeeRefund refund) => new(refund.EventFeeRefundId, refund.Amount, refund.RefundedOn, refund.Note, refund.Status, refund.ConfirmedBy, refund.ConfirmedAt, refund.RevokedBy, refund.RevokedAt, refund.RevokeReason);

    public static string? Text(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>Adds the confirmed external refund to every collected event-fee invoice of the list.</summary>
    public static async Task<IReadOnlyList<InvoiceResultV1>> WithRefundsAsync(IEventFeeRefundStore? store, IReadOnlyList<InvoiceResultV1> invoices, CancellationToken ct)
    {
        var ids = invoices.Where(i => i.SourceType == InvoiceSourceType.EVENT_FEE && i.Status == InvoiceStatus.PAID).Select(i => i.InvoiceId).ToArray();
        if (store is null || ids.Length == 0)
            return invoices;
        var refunds = (await store.ConfirmedAsync(ids, ct)).ToDictionary(r => r.InvoiceId);
        return invoices.Select(i => refunds.TryGetValue(i.InvoiceId, out var refund) ? i with { ExternalRefund = View(refund) } : i).ToArray();
    }
}
