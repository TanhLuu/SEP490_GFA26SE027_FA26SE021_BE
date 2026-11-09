using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Domain.Entities;
// Immutable credential versions: deactivation never changes keys used by existing intents.
public sealed class PayoutAccount
{
    public Guid PayoutAccountId { get; set; }
    public string ScopeType { get; set; } = string.Empty;
    public Guid? TenantId { get; set; }
    public string MerchantId { get; set; } = string.Empty;
    public byte[] CredentialCiphertext { get; set; } = [];
    public string CredentialKeyVersion { get; set; } = string.Empty;
    public ActiveStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid Version { get; set; }
}
