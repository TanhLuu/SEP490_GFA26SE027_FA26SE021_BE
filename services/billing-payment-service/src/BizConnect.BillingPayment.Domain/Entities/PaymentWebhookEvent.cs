using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class PaymentWebhookEvent
{
    public Guid PaymentWebhookEventId { get; set; }
    public PaymentProvider ProviderCode { get; set; }
    public string ProviderEventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Payload { get; set; } = "{}";
    public bool SignatureValid { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public WebhookStatus Status { get; set; }
}