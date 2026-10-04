using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class PaymentIntent
{
    public Guid PaymentIntentId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid PaymentChannelId { get; set; }
    public Guid? TenantPaymentConfigurationId { get; set; }
    public string? DestinationReferenceSnapshot { get; set; }
    public Guid ClientRequestId { get; set; }
    public decimal RequestedAmount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public PaymentIntentStatus Status { get; set; }
    public string? ProviderReference { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}