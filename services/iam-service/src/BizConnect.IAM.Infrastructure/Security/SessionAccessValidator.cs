using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>Rejects signed tokens whose live account, stamp, session, device or MFA state is no longer valid.</summary>
public sealed class SessionAccessValidator(IAMDbContext db, IAccountLifecycleStore accounts,
    SessionOptions options, TimeProvider clock) : ISessionAccessValidator
{
    public Task<bool> ValidateAsync(Guid accountId, Guid sessionId, Guid stamp, CancellationToken ct, bool mfa = false)
        => accounts.TransactionAsync(async cancel =>
        {
            // Serialize validation/activity against credential changes and revocations.
            // SELECT FOR UPDATE is a lock, not a per-request activity UPDATE.
            var account = await accounts.LockAccountAsync(accountId, cancel);
            if (account?.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null) return false;
            var state = await db.AccountSecurityStates.AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == accountId, cancel);
            if (state?.SecurityStamp != stamp) return false;
            var session = await db.Sessions.SingleOrDefaultAsync(x => x.SessionId == sessionId && x.AccountId == accountId, cancel);
            var now = clock.GetUtcNow();
            if (session is null || session.RevokedAt is not null || session.IdleExpiresAt <= now || session.AbsoluteExpiresAt <= now) return false;
            if (mfa && session.MfaVerifiedAt is null) return false;
            if (session.DeviceId is { } device && !await db.Devices.AnyAsync(x => x.DeviceId == device &&
                x.AccountId == accountId && x.RevokedAt == null, cancel)) return false;
            if (now - session.LastSeenAt >= options.ActivityUpdateInterval)
            {
                session.LastSeenAt = now;
                session.IdleExpiresAt = now + options.IdleTimeout < session.AbsoluteExpiresAt
                    ? now + options.IdleTimeout : session.AbsoluteExpiresAt;
            }
            return true;
        }, ct);
}
