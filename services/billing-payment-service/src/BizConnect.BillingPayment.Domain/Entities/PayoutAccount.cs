using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Domain.Entities;
// Immutable credential versions: deactivation never changes keys used by existing intents.
// An association's account receives money only once a Super Admin has approved it (ReviewStatus APPROVED).
public sealed class PayoutAccount
{
    public Guid PayoutAccountId { get; set; }
    public string ScopeType { get; set; } = string.Empty;
    public Guid? TenantId { get; set; }
    public string MerchantId { get; set; } = string.Empty;
    public byte[] CredentialCiphertext { get; set; } = [];
    public string CredentialKeyVersion { get; set; } = string.Empty;
    public ActiveStatus Status { get; set; }
    public PayoutReviewStatus ReviewStatus { get; set; } = PayoutReviewStatus.APPROVED;
    /// <summary>Bank account declared by the submitter (NAPAS BIN, bank name, number, holder).</summary>
    public string? BankBin { get; set; }
    public string? BankName { get; set; }
    public string? AccountNumber { get; set; }
    public string? AccountHolder { get; set; }
    /// <summary>Bank account PayOS reported, in a signed response, for these keys when they were submitted.</summary>
    public string? ProviderBankBin { get; set; }
    public string? ProviderAccountNumber { get; set; }
    public string? ProviderAccountName { get; set; }
    public DateTimeOffset? ProviderCheckedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }
    /// <summary>Set while a Super Admin has locked the approved account (it receives nothing); cleared on unlock.</summary>
    public Guid? LockedBy { get; set; }
    public DateTimeOffset? LockedAt { get; set; }
    /// <summary>Last unlock by a Super Admin.</summary>
    public Guid? UnlockedBy { get; set; }
    public DateTimeOffset? UnlockedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid Version { get; set; }
}
