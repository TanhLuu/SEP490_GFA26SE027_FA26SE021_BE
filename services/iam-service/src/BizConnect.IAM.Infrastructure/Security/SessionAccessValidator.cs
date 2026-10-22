using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>Rejects signed tokens whose live account, stamp, session, device or MFA state is no longer valid.
/// A session validated recently is answered from Redis (<see cref="SessionStateCache"/>) until its activity is due again;
/// any security-relevant write invalidates every cached session immediately. Without Redis, every request uses PostgreSQL.</summary>
public sealed class SessionAccessValidator(IAMDbContext db, IAccountLifecycleStore accounts,
    SessionOptions options, TimeProvider clock, SessionStateCache? cache = null) : ISessionAccessValidator
{
    public async Task<bool> ValidateAsync(Guid accountId, Guid sessionId, Guid stamp, CancellationToken ct, bool mfa = false)
    {
        var now = clock.GetUtcNow();
        string? generation = null;
        if (cache is { Enabled: true })
        {
            // The generation is read before PostgreSQL, so a revocation committed meanwhile also outdates what is cached below.
            (var cached, generation) = await cache.ReadAsync(sessionId, ct);
            if (cached is not null && cached.AccountId == accountId && cached.Stamp == stamp && (!mfa || cached.MfaVerified)
                && cached.IdleExpiresAt > now && cached.AbsoluteExpiresAt > now && now - cached.LastSeenAt < options.ActivityUpdateInterval)
                return true;
        }
        CachedSession? state = null;
        bool valid;
        using (SessionStateCache.ActivityScope())
            valid = await accounts.TransactionAsync(async cancel =>
            {
                // Serialize validation/activity against credential changes and revocations.
                // SELECT FOR UPDATE is a lock, not a per-request activity UPDATE.
                var account = await accounts.LockAccountAsync(accountId, cancel);
                if (account?.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null) return false;
                var credential = await accounts.CredentialAsync(accountId, cancel);
                if (credential is null || credential.MustChangePassword) return false;
                var security = await db.AccountSecurityStates.AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == accountId, cancel);
                if (security?.SecurityStamp != stamp) return false;
                var session = await db.Sessions.SingleOrDefaultAsync(x => x.SessionId == sessionId && x.AccountId == accountId, cancel);
                if (session is null || session.RevokedAt is not null || session.IdleExpiresAt <= now || session.AbsoluteExpiresAt <= now) return false;
                if (mfa && session.MfaVerifiedAt is null) return false;
                var device = session.DeviceId is { } deviceId
                    ? await db.Devices.SingleOrDefaultAsync(x => x.DeviceId == deviceId && x.AccountId == accountId, cancel)
                    : null;
                if (session.DeviceId is not null && (device is null || device.RevokedAt is not null)) return false;
                if (now - session.LastSeenAt >= options.ActivityUpdateInterval)
                {
                    session.LastSeenAt = now;
                    if (device is not null && device.LastSeenAt < now) device.LastSeenAt = now;
                    session.IdleExpiresAt = now + options.IdleTimeout < session.AbsoluteExpiresAt
                        ? now + options.IdleTimeout : session.AbsoluteExpiresAt;
                }
                state = new(accountId, stamp, session.IdleExpiresAt, session.AbsoluteExpiresAt, session.LastSeenAt, session.MfaVerifiedAt is not null);
                return true;
            }, ct);
        if (valid && state is not null && generation is not null)
            await cache!.RememberAsync(sessionId, state, generation, now, ct);
        return valid;
    }
}
