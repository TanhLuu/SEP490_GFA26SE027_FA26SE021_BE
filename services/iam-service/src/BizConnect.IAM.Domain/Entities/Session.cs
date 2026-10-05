using BizConnect.IAM.Domain.Enums;
using System.Net;

namespace BizConnect.IAM.Domain.Entities;

/// <summary>Server-side authentication lifetime and revocation state, independent of signed JWT expiry. No access JWT is stored.</summary>
public sealed class Session
{
    public Guid SessionId { get; set; }
    public Guid AccountId { get; set; }
    public Guid? DeviceId { get; set; }
    public IPAddress? IpAddress { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset IdleExpiresAt { get; set; }
    public DateTimeOffset AbsoluteExpiresAt { get; set; }
    public DateTimeOffset? MfaVerifiedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? RevokedByAccountId { get; set; }
    public string? RevokeReason { get; set; }
}
