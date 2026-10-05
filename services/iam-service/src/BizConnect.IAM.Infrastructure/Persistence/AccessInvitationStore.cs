using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Invitations;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Persistence;

public sealed class AccessInvitationStore(IAMDbContext db) : IAccessInvitationStore
{
    public Task<AccessInvitation?> FindAsync(Guid id, CancellationToken ct) => db.AccessInvitations.AsNoTracking().SingleOrDefaultAsync(i => i.InvitationId == id, ct);
    public Task<AccessInvitation?> FindAsync(byte[] hash, CancellationToken ct) => db.AccessInvitations.AsNoTracking().SingleOrDefaultAsync(i => i.TokenHash == hash, ct);
    public Task<bool> PendingAsync(string email, Guid roleId, Scope scope, DateTimeOffset now, Guid? excluding, CancellationToken ct)
    {
        var type = InvitationRules.Target(scope.Type, scope.Id ?? Guid.Empty);
        return db.AccessInvitations.AnyAsync(i => i.InviteeEmail.ToLower() == email && i.RoleId == roleId && i.TargetScopeType == type &&
            i.TargetScopeId == scope.Id && i.Status == AccessInvitationStatus.PENDING && i.ExpiresAt > now && (!excluding.HasValue || i.InvitationId != excluding), ct);
    }
    public async Task<bool> CancelAsync(AccessInvitation invitation, DateTimeOffset now, CancellationToken ct) =>
        await db.AccessInvitations.Where(i => i.InvitationId == invitation.InvitationId && i.Version == invitation.Version &&
            (i.Status == AccessInvitationStatus.PENDING || i.Status == AccessInvitationStatus.EXPIRED))
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, AccessInvitationStatus.CANCELLED).SetProperty(i => i.CancelledAt, now).SetProperty(i => i.Version, i => i.Version + 1), ct) == 1;
    public async Task<bool> ConsumeAsync(AccessInvitation invitation, Guid accountId, DateTimeOffset now, CancellationToken ct)
    {
        // Version, hash, status and expiry belong in the UPDATE predicate: a prior read cannot arbitrate accept/cancel/resend races.
        // A newly invited account must exist for the accepted_by FK; this flush is still inside the caller's transaction.
        await db.SaveChangesAsync(ct);
        return await db.AccessInvitations.Where(i => i.InvitationId == invitation.InvitationId && i.TokenHash == invitation.TokenHash && i.Version == invitation.Version &&
            i.Status == AccessInvitationStatus.PENDING && i.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, AccessInvitationStatus.ACCEPTED).SetProperty(i => i.AcceptedByAccountId, accountId)
                .SetProperty(i => i.AcceptedAt, now).SetProperty(i => i.Version, i => i.Version + 1), ct) == 1;
    }
    public Task<AccountRoleAssignment?> AcceptedAssignmentAsync(Guid invitationId, Guid accountId, CancellationToken ct) => db.AccountRoleAssignments.AsNoTracking()
        .SingleOrDefaultAsync(a => a.GrantSourceType == RoleGrantSourceType.INVITATION && a.GrantSourceId == invitationId && a.AccountId == accountId, ct);
    public async Task<Page<InvitationView>> ListAsync(Scope scope, AccessInvitationStatus? status, string? email, int page, int size, CancellationToken ct)
    {
        var type = InvitationRules.Target(scope.Type, scope.Id ?? Guid.Empty);
        var query = db.AccessInvitations.AsNoTracking().Where(i => i.TargetScopeType == type && i.TargetScopeId == scope.Id);
        if (status.HasValue) query = query.Where(i => i.Status == status);
        if (email is not null) query = query.Where(i => i.InviteeEmail.ToLower() == email);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(i => i.CreatedAt).ThenBy(i => i.InvitationId).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new(rows.Select(AccessInvitationService.View).ToArray(), page, size, total);
    }
    public void Add(AccessInvitation invitation) => db.AccessInvitations.Add(invitation);
}
