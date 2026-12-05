using BizConnect.BillingPayment.Application.Features.EventFeeRefunds;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.UnitTests.Common;

/// <summary>External refund statements kept in memory next to the invoices of a <see cref="Ledger"/>.</summary>
public sealed class RefundLedger(Ledger invoices) : IEventFeeRefundStore
{
    public readonly List<EventFeeRefund> Refunds = new();
    public int Saves { get; private set; }

    public EventFeeRefund Add(Invoice invoice, Guid registration, Guid account)
    {
        var refund = new EventFeeRefund
        {
            EventFeeRefundId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, TenantId = invoice.TenantId, RegistrationId = registration,
            Amount = invoice.PaidAmount, RefundedOn = new DateOnly(2026, 10, 30), Status = ExternalRefundStatus.CONFIRMED,
            ConfirmedBy = account, ConfirmedAt = TestData.T0.AddHours(-1)
        };
        Refunds.Add(refund);
        return refund;
    }

    public Task<IReadOnlyList<EventFeeRefund>> ConfirmedAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<EventFeeRefund>>(Refunds.Where(r => ids.Contains(r.InvoiceId) && r.Status == ExternalRefundStatus.CONFIRMED).ToList());

    public Task<EventFeeRefund?> ConfirmedForUpdateAsync(Guid invoice, CancellationToken ct) =>
        Task.FromResult(Refunds.SingleOrDefault(r => r.InvoiceId == invoice && r.Status == ExternalRefundStatus.CONFIRMED));

    public Task<IReadOnlyList<EventFeeRefund>> HistoryAsync(Guid invoice, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<EventFeeRefund>>(Refunds.Where(r => r.InvoiceId == invoice).OrderByDescending(r => r.ConfirmedAt).ToList());

    public Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct) =>
        invoices.EventFeeInvoicesAsync(tenant, registrations, ct);

    public Task<T> InInvoiceLockAsync<T>(Guid invoice, Func<Task<T>> operation, CancellationToken ct) => operation();
    void IEventFeeRefundStore.Add(EventFeeRefund refund) => Refunds.Add(refund);

    public Task SaveAsync(CancellationToken ct)
    {
        Saves++;
        return Task.CompletedTask;
    }
}
