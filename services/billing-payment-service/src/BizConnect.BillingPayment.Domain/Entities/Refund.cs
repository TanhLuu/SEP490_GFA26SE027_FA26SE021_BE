using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

// Refund identity remains stable for retries; original transaction history is preserved.
public sealed class Refund
{
    public Guid RefundId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid OriginalTransactionId { get; set; }
    public Guid RequestedByAccountId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public RefundStatus Status { get; set; }
    public string? ProviderRefundId { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}