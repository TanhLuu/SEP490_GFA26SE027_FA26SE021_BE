using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Notification;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Integration;

/// <summary>
/// Hands an association administrator (or business owner) account over to a new person when the previous holder
/// left or lost control of it. The account keeps its identity, so the association or company it administers stays
/// bound to it; everything personal is replaced: email, name, password (temporary, must change), MFA and sessions.
/// The new person must verify the new email and change the temporary password before receiving normal access.
/// </summary>
public sealed class AccountHandoverService(IAMDbContext db, IPasswordHasher hasher, PasswordPolicy policy,
    NotificationEmailSender sender, IScopedAuthorizationService authorization, ICurrentAccount current,
    IAccountLifecycleStore accounts, IAccountAdministrationStore store, AccountLifecycleService lifecycle, TimeProvider clock)
{
    public async Task<AccountHandoverResult> HandOverAsync(Guid id, AccountHandoverRequest request, CancellationToken ct)
    {
        if (!current.IsAuthenticated) throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
        var actor = current.AccountId;
        var decision = await authorization.AuthorizeAsync(actor, current.SessionId, "iam.accounts.manage", new(ScopeType.PLATFORM, null), ct);
        if (!decision.Allowed) throw new IamException(decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", ErrorKind.Forbidden);
        var reason = AccountAdministrationRules.Reason(request.Reason);
        var email = AccountValidation.Email(request.Email);
        var profile = AccountValidation.Profile(request.DisplayName, null);
        if (id == actor) throw new IamException("CANNOT_CHANGE_OWN_ADMIN_STATE", ErrorKind.Conflict);
        string? password = TemporaryPassword.Generate(policy);
        var requestId = Guid.NewGuid();
        Account account;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await AuthorizationStore.LockAsync(db, ct);
            account = await db.Accounts.SingleOrDefaultAsync(a => a.AccountId == id, ct)
                ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            ScopeRules.Version(account.Version, request.Version);
            var now = clock.GetUtcNow();
            // Platform administrators are never handed over; each holds their own account.
            if (await (from grant in db.AccountRoleAssignments join role in db.Roles on grant.RoleId equals role.RoleId
                    where grant.AccountId == id && grant.Status == RoleAssignmentStatus.ACTIVE && grant.RevokedAt == null
                        && role.RoleType == RoleType.SYSTEM && role.Code == "SUPER_ADMIN"
                    select grant).AnyAsync(ct))
                throw new IamException("SUPER_ADMIN_HANDOVER_FORBIDDEN", ErrorKind.Conflict);
            if (account.Status == AccountStatus.DEACTIVATED) throw new IamException("INVALID_ACCOUNT_STATE_TRANSITION", ErrorKind.Conflict);
            if (await db.Accounts.AnyAsync(a => a.AccountId != id && a.Email.ToLower() == email, ct))
                throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
            var credential = await db.PasswordCredentials.SingleOrDefaultAsync(c => c.AccountId == id, ct)
                ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            var state = await db.AccountSecurityStates.SingleOrDefaultAsync(s => s.AccountId == id, ct)
                ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            var previous = account.Status;
            account.Email = email; account.DisplayName = profile.DisplayName; account.Phone = null;
            account.EmailVerifiedAt = null; account.Status = AccountStatus.PENDING_VERIFICATION;
            account.StatusReason = reason; account.StatusChangedByAccountId = actor; account.StatusChangedAt = account.UpdatedAt = now;
            credential.PasswordHash = hasher.HashPassword(password); credential.Algorithm = hasher.Algorithm;
            credential.PasswordChangedAt = now; credential.MustChangePassword = true;
            credential.CredentialVersion = checked(credential.CredentialVersion + 1);
            state.SecurityStamp = Guid.NewGuid(); state.FailedLoginCount = 0; state.LockedUntil = null; state.UpdatedAt = now;
            await db.MfaFactors.Where(f => f.AccountId == id && f.Status != MfaFactorStatus.REVOKED)
                .ExecuteUpdateAsync(set => set.SetProperty(f => f.Status, MfaFactorStatus.REVOKED).SetProperty(f => f.RevokedAt, now), ct);
            await accounts.InvalidateAsync(id, AccountActionTokenPurpose.PASSWORD_RESET, now, ct);
            await accounts.InvalidateAsync(id, AccountActionTokenPurpose.EMAIL_VERIFICATION, now, ct);
            await accounts.RevokeSessionsAsync(id, "ADMIN_HANDOVER", now, ct);
            accounts.AddEvent(new OutboxMessage
            {
                EventId = requestId, EventType = "AccountHandedOver", AggregateType = "Account", AggregateId = id, PayloadVersion = 1,
                OccurredAt = now, Status = OutboxMessageStatus.PENDING,
                // No email, name or credential enters the audit payload; only who, when, why and the status change.
                Payload = JsonSerializer.SerializeToDocument(new { actorAccountId = actor, targetAccountId = id, action = "AccountHandedOver",
                    reason, change = new { previousStatus = previous.ToString(), status = AccountStatus.PENDING_VERIFICATION.ToString() }, occurredAt = now })
            });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        bool accepted;
        try { accepted = await sender.SendAdministratorWelcomeAsync(requestId, id, email, profile.DisplayName, password, ct); }
        finally { password = null; }
        if (accepted) await lifecycle.ResendVerificationAsync(email, ct);
        var detail = await store.DetailAsync(id, clock.GetUtcNow(), ct) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        return new(detail.Account, accepted);
    }
}
