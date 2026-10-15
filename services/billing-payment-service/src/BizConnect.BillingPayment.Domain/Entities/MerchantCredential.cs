using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

// Each save creates an immutable credential version. Existing intents retain their original version.
public sealed class MerchantCredential
{
    public Guid MerchantCredentialId { get; set; }
    public string ScopeType { get; set; } = string.Empty;
    public Guid ScopeId { get; set; }
    public Guid PaymentChannelId { get; set; }
    public PaymentProvider ProviderCode { get; set; }
    public Guid? TenantPaymentConfigurationId { get; set; }
    public string MerchantId { get; set; } = string.Empty;
    public byte[] CredentialCiphertext { get; set; } = [];
    public string CredentialKeyVersion { get; set; } = string.Empty;
    public bool IsCurrent { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
