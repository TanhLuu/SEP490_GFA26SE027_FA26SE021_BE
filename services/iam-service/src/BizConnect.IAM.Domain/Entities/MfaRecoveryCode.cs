using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Single-use recovery hash. UsedAt must be set by a conditional update, not a separate read/check/write.</summary>
public sealed class MfaRecoveryCode
{
    public Guid RecoveryCodeId { get; set; }
    public Guid FactorId { get; set; }
    public required byte[] CodeHash { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}
