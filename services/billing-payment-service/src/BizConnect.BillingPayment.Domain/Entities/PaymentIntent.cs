using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class PaymentIntent
{
    public Guid PaymentIntentId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid PaymentChannelId { get; set; }
    public Guid? TenantPaymentConfigurationId { get; set; }
    public Guid? MerchantCredentialId { get; set; }
    public string? DestinationReferenceSnapshot { get; set; }
    public Guid ClientRequestId { get; set; }
    public decimal RequestedAmount { get; set; }
    public PaymentIntentStatus Status { get; set; }
    public string? ProviderReference { get; set; }
    public string? CheckoutUrl { get; set; }
    public string? ProviderDetails { get; set; }
    public DateTimeOffset? ProviderSyncedAt { get; set; }
    public string? ProviderStatus { get; set; }
    public decimal? ProviderAmountPaid { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
