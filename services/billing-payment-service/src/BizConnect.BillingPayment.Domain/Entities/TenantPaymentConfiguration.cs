using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

// Association destination references only. The platform destination is a separately managed merchant credential.
public sealed class TenantPaymentConfiguration
{
    public Guid TenantPaymentConfigurationId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PaymentChannelId { get; set; }
    public DestinationType DestinationType { get; set; }
    public string DestinationReference { get; set; } = string.Empty;
    public string? SecretReference { get; set; }
    public VerificationMethod VerificationMethod { get; set; }
    public bool IsDefault { get; set; }
    public ActiveStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}