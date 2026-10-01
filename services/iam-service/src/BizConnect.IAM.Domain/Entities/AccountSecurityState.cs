using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Mutable authentication evidence and security stamp; changes coordinate under the account row lock to invalidate stale JWT sessions.</summary>
public sealed class AccountSecurityState
{
    public Guid AccountId { get; set; }
    public int FailedLoginCount { get; set; } = 0;
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset? LastSuccessfulLoginAt { get; set; }
    public DateTimeOffset? LastFailedLoginAt { get; set; }
    public DateTimeOffset? LastMfaFailureAt { get; set; }
    public Guid SecurityStamp { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
