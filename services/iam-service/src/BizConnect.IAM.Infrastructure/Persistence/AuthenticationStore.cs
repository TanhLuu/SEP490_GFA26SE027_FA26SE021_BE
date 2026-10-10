using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Persistence;

public sealed class AuthenticationStore(IAMDbContext db) : IAuthenticationStore
{
    public Task<Device?> DeviceAsync(Guid accountId, byte[] hash, CancellationToken ct)
        => db.Devices.SingleOrDefaultAsync(x => x.AccountId == accountId && x.DeviceIdentifierHash == hash, ct);
    public Task<Device?> DeviceAsync(Guid accountId, Guid deviceId, CancellationToken ct)
        => db.Devices.SingleOrDefaultAsync(x => x.AccountId == accountId && x.DeviceId == deviceId, ct);
    public Task<Session?> SessionAsync(Guid accountId, Guid sessionId, CancellationToken ct)
        => db.Sessions.SingleOrDefaultAsync(x => x.AccountId == accountId && x.SessionId == sessionId, ct);
    public Task<Guid?> RefreshOwnerAsync(byte[] hash, CancellationToken ct)
        => (from token in db.RefreshTokens.AsNoTracking() join session in db.Sessions.AsNoTracking()
            on token.SessionId equals session.SessionId where token.TokenHash == hash select (Guid?)session.AccountId).SingleOrDefaultAsync(ct);
    public Task<RefreshToken?> RefreshAsync(byte[] hash, CancellationToken ct)
        => db.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
    public async Task<bool> ConsumeAsync(Guid tokenId, DateTimeOffset now, CancellationToken ct)
        // Compare-and-update makes one rotation the winner; read/check/write could mint two live descendants.
        => await db.RefreshTokens.Where(x => x.RefreshTokenId == tokenId && x.ConsumedAt == null &&
                x.RevokedAt == null && x.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, now), ct) == 1;
    public async Task RevokeAsync(Guid accountId, Guid? sessionId, Guid? deviceId, string reason, DateTimeOffset now, CancellationToken ct)
    {
        var scope = db.Sessions.Where(x => x.AccountId == accountId &&
            (sessionId == null || x.SessionId == sessionId) && (deviceId == null || x.DeviceId == deviceId));
        await scope.Where(x => x.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now)
            .SetProperty(x => x.RevokedByAccountId, accountId).SetProperty(x => x.RevokeReason, reason), ct);
        await db.RefreshTokens.Where(x => x.RevokedAt == null && scope.Any(s => s.SessionId == x.SessionId))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
    }
    public async Task<IReadOnlyList<SessionView>> SessionsAsync(Guid accountId, Guid currentSession, CancellationToken ct, int page = 1, int pageSize = 20)
    {
        var rows = await (from s in db.Sessions.AsNoTracking()
            // An MFA challenge creates a session before authentication succeeds. Only token
            // issuance (password-only login or completed MFA) makes it a signed-in session.
            where s.AccountId == accountId && db.RefreshTokens.Any(t => t.SessionId == s.SessionId)
            join d in db.Devices.AsNoTracking().Where(x => x.AccountId == accountId) on s.DeviceId equals d.DeviceId into devices
            from d in devices.DefaultIfEmpty() orderby s.CreatedAt descending, s.SessionId select new { Session = s, Device = d }).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return rows.Select(x => new SessionView(x.Session.SessionId, x.Session.DeviceId, x.Device?.DeviceName,
            x.Device?.Platform, x.Device?.Browser, x.Session.IpAddress?.ToString(), x.Session.CreatedAt,
            x.Session.LastSeenAt, x.Session.IdleExpiresAt, x.Session.AbsoluteExpiresAt, x.Session.MfaVerifiedAt is not null,
            x.Session.RevokedAt, x.Session.SessionId == currentSession)).ToList();
    }
    public async Task<IReadOnlyList<DeviceView>> DevicesAsync(Guid accountId, CancellationToken ct, int page = 1, int pageSize = 20)
        => await db.Devices.AsNoTracking().Where(x => x.AccountId == accountId).OrderByDescending(x => x.LastSeenAt).ThenBy(x => x.DeviceId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new DeviceView(x.DeviceId, x.DeviceName, x.Platform, x.Browser, x.FirstSeenAt, x.LastSeenAt, x.RevokedAt)).ToListAsync(ct);
    public void Add(Device device) => db.Devices.Add(device);
    public void Add(Session session) => db.Sessions.Add(session);
    public void Add(RefreshToken token) => db.RefreshTokens.Add(token);
}
