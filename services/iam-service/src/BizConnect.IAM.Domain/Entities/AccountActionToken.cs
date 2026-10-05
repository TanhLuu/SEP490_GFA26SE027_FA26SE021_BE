using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Purpose-bound hash-only action secret. Expiry, invalidation and conditional consumption jointly enforce single use.</summary>
public sealed class AccountActionToken
{
    public Guid TokenId { get; set; }
    public Guid AccountId { get; set; }
    public AccountActionTokenPurpose Purpose { get; set; }
    public required byte[] TokenHash { get; set; }
    public string? TargetEmail { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset? InvalidatedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
