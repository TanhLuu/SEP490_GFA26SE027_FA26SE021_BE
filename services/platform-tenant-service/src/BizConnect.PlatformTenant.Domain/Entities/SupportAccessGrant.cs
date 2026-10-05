using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class SupportAccessGrant
{
    private SupportAccessGrant()
    {
    }

    public Guid GrantId { get; private set; }
    public Guid SupportRequestId { get; private set; }
    public Guid GrantedToAccountId { get; private set; }
    public string ScopeCode { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public DateTimeOffset GrantedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public SupportRequest SupportRequest { get; private set; } = null!;

    public static SupportAccessGrant Create(
        Guid supportRequestId,
        Guid grantedToAccountId,
        string? scopeCode,
        string? reason,
        DateTimeOffset grantedAt,
        DateTimeOffset expiresAt)
    {
        Guard.NotEmpty(supportRequestId, nameof(SupportRequestId));
        Guard.NotEmpty(grantedToAccountId, nameof(GrantedToAccountId));
        var granted = grantedAt.ToUniversalTime();
        var expires = expiresAt.ToUniversalTime();
        if (expires <= granted)
        {
            throw new DomainValidationException("ExpiresAt must be later than GrantedAt.");
        }

        return new SupportAccessGrant
        {
            GrantId = Guid.NewGuid(),
            SupportRequestId = supportRequestId,
            GrantedToAccountId = grantedToAccountId,
            ScopeCode = Guard.Required(scopeCode, 150, nameof(ScopeCode)),
            Reason = Guard.Required(reason, nameof(Reason)),
            GrantedAt = granted,
            ExpiresAt = expires
        };
    }

    public bool IsValidAt(Guid accountId, string scopeCode, DateTimeOffset now) =>
        GrantedToAccountId == accountId
        && string.Equals(ScopeCode, scopeCode, StringComparison.Ordinal)
        && GrantedAt <= now.ToUniversalTime()
        && now.ToUniversalTime() < ExpiresAt
        && !RevokedAt.HasValue;

    public bool Revoke(DateTimeOffset revokedAt)
    {
        if (RevokedAt.HasValue)
        {
            return false;
        }

        RevokedAt = revokedAt.ToUniversalTime();
        return true;
    }
}
