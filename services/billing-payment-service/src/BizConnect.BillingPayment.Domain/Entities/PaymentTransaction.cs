using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class PaymentTransaction
{
    public Guid PaymentTransactionId { get; set; }
    public Guid? PaymentIntentId { get; set; }
    public Guid PaymentChannelId { get; set; }
    public string? ProviderTransactionId { get; set; }
    public TransactionType TransactionType { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public PaymentTransactionStatus Status { get; set; }
    public DateTimeOffset? OccurredAt { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public string? FailureCode { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}