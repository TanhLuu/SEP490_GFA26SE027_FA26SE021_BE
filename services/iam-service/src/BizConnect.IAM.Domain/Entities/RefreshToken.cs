using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Hash-only member of a session token chain. Consumed parents remain as replay evidence; raw refresh strings are never persisted.</summary>
public sealed class RefreshToken
{
    public Guid RefreshTokenId { get; set; }
    public Guid SessionId { get; set; }
    public Guid? ParentTokenId { get; set; }
    public required byte[] TokenHash { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset? ReuseDetectedAt { get; set; }
}
