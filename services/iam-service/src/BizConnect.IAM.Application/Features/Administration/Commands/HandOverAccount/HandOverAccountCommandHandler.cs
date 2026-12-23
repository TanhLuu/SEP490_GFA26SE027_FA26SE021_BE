using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.HandOverAccount;

/// <summary>
/// Hands an association administrator (or business owner) account over to a new person when the previous holder
/// left or lost control of it. The account keeps its identity, so the association or company it administers stays
/// bound to it; everything personal is replaced: email, name, password (temporary, must change), MFA and sessions.
/// The new person must verify the new email and change the temporary password before receiving normal access.
/// </summary>
public sealed class HandOverAccountCommandHandler(IProvisioningLedger ledger, IProvisioningLookups lookups,
    IAccountLifecycleStore accounts, IAccountAdministrationStore store, IPasswordHasher hasher, PasswordPolicy policy,
    IAdministratorWelcomeSender sender, IScopedAuthorizationService authorization, ICurrentAccount current,
    AccountActions lifecycle, TimeProvider clock) : IRequestHandler<HandOverAccountCommand, AccountHandoverResult>
{
    public async Task<AccountHandoverResult> Handle(HandOverAccountCommand command, CancellationToken ct)
    {
        var (id, request) = (command.AccountId, command.Request);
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
        await ledger.InLockAsync(async cancel =>
        {
            var account = await accounts.LockAccountAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            ScopeRules.Version(account.Version, request.Version);
            var now = clock.GetUtcNow();
            // Platform administrators are never handed over; each holds their own account.
            if (await lookups.HoldsSuperAdminAsync(id, cancel)) throw new IamException("SUPER_ADMIN_HANDOVER_FORBIDDEN", ErrorKind.Conflict);
            // An association removes and adds its own Staff.
            if ((await store.DetailAsync(id, now, cancel))?.IsStaff == true) throw new IamException("STAFF_HANDOVER_FORBIDDEN", ErrorKind.Conflict);
            if (await lookups.EmailTakenAsync(email, id, cancel)) throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
            var credential = await accounts.CredentialAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            var state = await accounts.SecurityAsync(id, cancel) ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            var previous = account.Status;
            account.Email = email; account.DisplayName = profile.DisplayName; account.Phone = null;
            account.EmailVerifiedAt = null; account.Status = AccountStatus.PENDING_VERIFICATION;
            account.StatusReason = reason; account.StatusChangedByAccountId = actor; account.StatusChangedAt = account.UpdatedAt = now;
            credential.PasswordHash = hasher.HashPassword(password); credential.Algorithm = hasher.Algorithm;
            credential.PasswordChangedAt = now; credential.MustChangePassword = true;
            credential.CredentialVersion = checked(credential.CredentialVersion + 1);
            state.SecurityStamp = Guid.NewGuid(); state.FailedLoginCount = 0; state.LockedUntil = null; state.UpdatedAt = now;
            await lookups.RevokeMfaFactorsAsync(id, now, cancel);
            await accounts.InvalidateAsync(id, AccountActionTokenPurpose.PASSWORD_RESET, now, cancel);
            await accounts.InvalidateAsync(id, AccountActionTokenPurpose.EMAIL_VERIFICATION, now, cancel);
            await accounts.RevokeSessionsAsync(id, now, cancel);
            accounts.AddEvent(new OutboxMessage
            {
                EventId = requestId, EventType = "AccountHandedOver", AggregateType = "Account", AggregateId = id, PayloadVersion = 1,
                OccurredAt = now,
                // No email, name or credential enters the audit payload; only who, when, why and the status change.
                Payload = JsonSerializer.SerializeToDocument(new { actorAccountId = actor, targetAccountId = id, action = "AccountHandedOver",
                    reason, change = new { previousStatus = previous.ToString(), status = AccountStatus.PENDING_VERIFICATION.ToString() }, occurredAt = now })
            });
            await ledger.SaveAsync(cancel);
            return true;
        }, ct);
        bool accepted;
        try { accepted = await sender.SendAccountHandoverAsync(requestId, id, email, profile.DisplayName, password, ct); }
        finally { password = null; }
        if (accepted) await lifecycle.RequestAsync(email, AccountActionTokenPurpose.EMAIL_VERIFICATION, ct);
        var detail = await store.DetailAsync(id, clock.GetUtcNow(), ct) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        return new(detail.Account, accepted);
    }
}
