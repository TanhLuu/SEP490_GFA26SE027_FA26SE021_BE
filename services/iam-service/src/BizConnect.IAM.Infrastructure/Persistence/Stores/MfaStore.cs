using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Persistence.Stores;

public sealed class MfaStore(IAMDbContext db) : IMfaStore, IMfaRequirementEvaluator, IAdministrationRoleReader
{
    public Task<MfaFactor?> ActiveAsync(Guid accountId, CancellationToken ct)
        => db.MfaFactors.AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == accountId && x.FactorType == MfaFactorType.TOTP && x.Status == MfaFactorStatus.ACTIVE, ct);
    public Task<MfaFactor?> PendingAsync(Guid accountId, Guid factorId, CancellationToken ct)
        => db.MfaFactors.AsNoTracking().SingleOrDefaultAsync(x => x.AccountId == accountId && x.FactorId == factorId && x.FactorType == MfaFactorType.TOTP && x.Status == MfaFactorStatus.PENDING, ct);
    public Task RevokePendingAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
        => db.MfaFactors.Where(x => x.AccountId == accountId && x.Status == MfaFactorStatus.PENDING)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, MfaFactorStatus.REVOKED).SetProperty(x => x.RevokedAt, now), ct);
    public async Task<bool> AcceptStepAsync(Guid factorId, MfaFactorStatus status, DateTimeOffset step, DateTimeOffset now, CancellationToken ct)
    {
        // Persist the accepted time step, not wall-clock arrival. Concurrent requests cannot spend the same OTP twice.
        var query = db.MfaFactors.Where(x => x.FactorId == factorId && x.Status == status && x.RevokedAt == null && (x.LastUsedAt == null || x.LastUsedAt < step));
        if (status == MfaFactorStatus.PENDING)
            return await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.LastUsedAt, step).SetProperty(x => x.VerifiedAt, now).SetProperty(x => x.Status, MfaFactorStatus.ACTIVE), ct) == 1;
        return await query.ExecuteUpdateAsync(s => s.SetProperty(x => x.LastUsedAt, step), ct) == 1;
    }
    public async Task RevokeFactorAsync(Guid factorId, DateTimeOffset now, CancellationToken ct)
    {
        await db.MfaFactors.Where(x => x.FactorId == factorId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, MfaFactorStatus.REVOKED).SetProperty(x => x.RevokedAt, now), ct);
        await ExpireCodesAsync(factorId, now, ct);
    }
    public Task ExpireCodesAsync(Guid factorId, DateTimeOffset now, CancellationToken ct)
        => db.MfaRecoveryCodes.Where(x => x.FactorId == factorId && x.UsedAt == null && (x.ExpiresAt == null || x.ExpiresAt > now))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAt, now), ct);
    public async Task<bool> ConsumeRecoveryAsync(Guid factorId, byte[] hash, DateTimeOffset now, CancellationToken ct)
        // One atomic update consumes the hash; checking UsedAt before a separate write would allow replay.
        => await db.MfaRecoveryCodes.Where(x => x.FactorId == factorId && x.CodeHash == hash && x.UsedAt == null && (x.ExpiresAt == null || x.ExpiresAt > now))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UsedAt, now), ct) == 1;
    public Task<int> RemainingAsync(Guid factorId, DateTimeOffset now, CancellationToken ct)
        => db.MfaRecoveryCodes.CountAsync(x => x.FactorId == factorId && x.UsedAt == null && (x.ExpiresAt == null || x.ExpiresAt > now), ct);
    public Task<bool> EverEnrolledAsync(Guid accountId, CancellationToken ct) => db.MfaFactors.AnyAsync(x => x.AccountId == accountId && x.VerifiedAt != null, ct);
    public async Task<bool> PromoteAsync(Guid accountId, Guid sessionId, DateTimeOffset now, DateTimeOffset idle, DateTimeOffset absolute, CancellationToken ct)
        // Only a pending, unexpired, refresh-less session may become authenticated; challenge replay cannot reissue a pair.
        => await db.Sessions.Where(x => x.AccountId == accountId && x.SessionId == sessionId && x.MfaVerifiedAt == null &&
                x.RevokedAt == null && x.IdleExpiresAt > now && x.AbsoluteExpiresAt > now && !db.RefreshTokens.Any(t => t.SessionId == sessionId))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.MfaVerifiedAt, now).SetProperty(x => x.LastSeenAt, now)
                .SetProperty(x => x.IdleExpiresAt, idle).SetProperty(x => x.AbsoluteExpiresAt, absolute), ct) == 1;
    public async Task RevokeOtherSessionsAsync(Guid accountId, Guid keepSessionId, DateTimeOffset now, CancellationToken ct)
    {
        var scope = db.Sessions.Where(x => x.AccountId == accountId && x.SessionId != keepSessionId);
        await scope.Where(x => x.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        await db.RefreshTokens.Where(x => x.RevokedAt == null && scope.Any(s => s.SessionId == x.SessionId)).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
    }
    public async Task<MfaDecision> EvaluateAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
    {
        var mandatory = await (from assignment in db.AccountRoleAssignments join role in db.Roles on assignment.RoleId equals role.RoleId
            where assignment.AccountId == accountId && assignment.Status == RoleAssignmentStatus.ACTIVE && assignment.RevokedAt == null &&
                assignment.EffectiveFrom <= now && (assignment.ExpiresAt == null || assignment.ExpiresAt > now) &&
                role.Status == RoleStatus.ACTIVE &&
                // Administrators and association staff (CUSTOM roles) must use MFA; business owners may opt in.
                (role.RoleType == RoleType.CUSTOM || role.RoleType == RoleType.SYSTEM && (role.Code == "SUPER_ADMIN" || role.Code == "ASSOCIATION_ADMIN"))
                select assignment.AssignmentId).AnyAsync(ct);
        var active = await db.MfaFactors.AnyAsync(x => x.AccountId == accountId && x.FactorType == MfaFactorType.TOTP && x.Status == MfaFactorStatus.ACTIVE, ct);
        return new(active ? MfaRequirement.ChallengeRequired : mandatory ? MfaRequirement.EnrollmentRequired : MfaRequirement.None, mandatory);
    }
    public Task<bool> HoldsAdministrationRoleAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) =>
        (from assignment in db.AccountRoleAssignments join role in db.Roles on assignment.RoleId equals role.RoleId
            where assignment.AccountId == accountId && assignment.Status == RoleAssignmentStatus.ACTIVE && assignment.RevokedAt == null &&
                assignment.EffectiveFrom <= now && (assignment.ExpiresAt == null || assignment.ExpiresAt > now) &&
                role.Status == RoleStatus.ACTIVE && role.Code != "BUSINESS_OWNER" select assignment.AssignmentId).AnyAsync(ct);
    public void Add(MfaFactor factor) => db.MfaFactors.Add(factor);
    public void Add(MfaRecoveryCode code) => db.MfaRecoveryCodes.Add(code);
}
