using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Invitations;

/// <summary>Issues and consumes fixed-email invitations without allowing a bearer token to select another account or scope.</summary>
/// <remarks>Acceptance revalidates the grantor's current authority, consumes the invitation and grants the assignment in
/// one transaction. Resend invalidates the old secret. The raw replacement is delivered after commit and never queued in Outbox.</remarks>
public sealed class AccessInvitationService(IAuthorizationStore transactions, IAccessInvitationStore store,
    IAccountLifecycleStore accounts, IScopedAuthorizationService authorization, InvitationDelegationValidator delegation,
    ICurrentAccount current, ISecureTokenService tokens, IAccessInvitationMessageSender sender, IPasswordHasher passwords,
    PasswordPolicy policy, AccessInvitationOptions options, TimeProvider clock)
{
    private Guid Actor => current.IsAuthenticated ? current.AccountId : throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
    private static Scope Scope(AccessInvitation invitation) => new(InvitationRules.Scope(invitation.TargetScopeType), invitation.TargetScopeId);
    public static InvitationView View(AccessInvitation i) => new(i.InvitationId, i.InviterAccountId, i.InviteeEmail, i.RoleId,
        InvitationRules.Scope(i.TargetScopeType), i.TargetScopeId, i.Status.ToString(), i.ExpiresAt, i.CreatedAt,
        i.AcceptedByAccountId, i.AcceptedAt, i.CancelledAt, i.Version);
    private async Task RequireAsync(string permission, Scope scope, CancellationToken ct, bool hide = false)
    {
        InvitationRules.Target(scope.Type, scope.Id ?? Guid.Empty);
        try { await delegation.RequireAssociationAdminAsync(Actor, scope, ct); }
        catch (IamException) when (hide) { throw new IamException("INVITATION_NOT_FOUND", ErrorKind.NotFound); }
        var decision = await authorization.AuthorizeAsync(Actor, current.SessionId, permission, scope, ct);
        if (!decision.Allowed) throw new IamException(hide ? "INVITATION_NOT_FOUND" : decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", hide ? ErrorKind.NotFound : ErrorKind.Forbidden);
    }
    public async Task<InvitationView> CreateAsync(CreateInvitationRequest request, CancellationToken ct = default)
    {
        var email = AccountValidation.Email(request.InviteeEmail);
        var target = new Scope(request.TargetScopeType, request.TargetScopeId);
        var result = await transactions.TransactionAsync(async cancel =>
        {
            var role = await delegation.ValidateAsync(Actor, current.SessionId, request.RoleId, target, cancel);
            var now = clock.GetUtcNow();
            if (await store.PendingAsync(email, request.RoleId, target, now, null, cancel)) throw new IamException("INVITATION_ALREADY_PENDING", ErrorKind.Conflict);
            var inviter = await accounts.FindAccountAsync(Actor, cancel) ?? throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
            var token = tokens.Generate();
            var invitation = New(email, role.RoleId, target, Actor, token.Hash, now);
            store.Add(invitation); Event("AccessInvitationCreated", invitation, Actor);
            return new Delivery(invitation, inviter.DisplayName, role.Name, token.RawToken);
        }, ct);
        await DeliverAsync(result, ct);
        return View(result.Invitation);
    }
    public async Task<InvitationInspection> InspectAsync(string token, CancellationToken ct = default)
    {
        var invitation = await FindTokenAsync(token, ct); Usable(invitation);
        var role = await RevalidateAsync(invitation, ct);
        return new(true, invitation.InviteeEmail, new(role.Code, role.Name), Scope(invitation).Type, invitation.TargetScopeId,
            invitation.ExpiresAt, await accounts.FindByEmailAsync(invitation.InviteeEmail, ct) is not null);
    }
    public Task<InvitationAcceptance> AcceptAsync(string token, CancellationToken ct = default) => transactions.TransactionAsync(async cancel =>
    {
        var invitation = await FindTokenAsync(token, cancel);
        var account = await accounts.LockAccountAsync(Actor, cancel) ?? throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
        var subject = await transactions.SubjectAsync(Actor, current.SessionId, cancel); var now = clock.GetUtcNow();
        if (!subject.Active || subject.Session is not { RevokedAt: null } session || session.IdleExpiresAt <= now || session.AbsoluteExpiresAt <= now)
            throw new IamException("ACCOUNT_NOT_ELIGIBLE", ErrorKind.Forbidden);
        if (AccountValidation.Email(account.Email) != invitation.InviteeEmail) throw new IamException("INVITATION_EMAIL_MISMATCH", ErrorKind.Forbidden);
        if (invitation.Status == AccessInvitationStatus.ACCEPTED && invitation.AcceptedByAccountId == account.AccountId)
        {
            var previous = await store.AcceptedAssignmentAsync(invitation.InvitationId, account.AccountId, cancel);
            if (previous is not null && previous.RoleId == invitation.RoleId && previous.TargetScopeType == Scope(invitation).Type && previous.TargetScopeId == invitation.TargetScopeId)
                return new InvitationAcceptance(invitation.InvitationId, account.AccountId, previous.AssignmentId, false);
        }
        Usable(invitation); await RevalidateAsync(invitation, cancel);
        return await CompleteAsync(invitation, account, false, cancel);
    }, ct);
    public async Task<InvitationAcceptance> RegisterAsync(RegisterInvitationRequest request, CancellationToken ct = default)
    {
        TokenHash(request.Token); policy.Validate(request.Password);
        var profile = AccountValidation.Profile(request.DisplayName, request.Phone);
        var hash = passwords.HashPassword(request.Password);
        return await transactions.TransactionAsync(async cancel =>
        {
            var invitation = await FindTokenAsync(request.Token, cancel); Usable(invitation);
            await RevalidateAsync(invitation, cancel);
            var existing = await accounts.FindByEmailAsync(invitation.InviteeEmail, cancel);
            if (existing is not null) throw new IamException(existing.Status == AccountStatus.PENDING_VERIFICATION
                ? "EXISTING_ACCOUNT_REQUIRES_SIGN_IN_OR_VERIFICATION" : "ACCOUNT_ALREADY_EXISTS_USE_SIGN_IN", ErrorKind.Conflict);
            var now = clock.GetUtcNow();
            var account = new Account { AccountId = Guid.NewGuid(), Email = invitation.InviteeEmail, DisplayName = profile.DisplayName, Phone = profile.Phone,
                CreationSource = AccountCreationSource.INVITATION, CreatedByAccountId = invitation.InviterAccountId, Status = AccountStatus.ACTIVE,
                EmailVerifiedAt = now, CreatedAt = now, UpdatedAt = now, StatusChangedAt = now };
            accounts.AddRegistration(account, new() { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
                new() { AccountId = account.AccountId, PasswordHash = hash, Algorithm = passwords.Algorithm, PasswordChangedAt = now, CredentialVersion = 1, MustChangePassword = false });
            return await CompleteAsync(invitation, account, true, cancel);
        }, ct);
    }
    private async Task<InvitationAcceptance> CompleteAsync(AccessInvitation invitation, Account account, bool created, CancellationToken ct)
    {
        var target = Scope(invitation); var now = clock.GetUtcNow();
        // Issuance cannot reserve authority. Recheck now so two invitations cannot give one recipient two roles.
        // This check, account creation, token consumption and the grant roll back together on conflict.
        await ActiveRoleAssignmentPolicy.CheckAsync(transactions, account.AccountId, now, ct);
        if (!await store.ConsumeAsync(invitation, account.AccountId, now, ct)) throw new IamException("INVITATION_INVALID");
        var assignment = RoleManagementService.NewAssignment(account.AccountId, invitation.RoleId, target, now, null,
            RoleGrantSourceType.INVITATION, invitation.InvitationId, now);
        transactions.Add(assignment);
        Event("AccessInvitationAccepted", invitation, account.AccountId, assignmentId: assignment.AssignmentId);
        Event("RoleAssignmentGranted", invitation, account.AccountId, assignmentId: assignment.AssignmentId);
        if (created) Event("InvitedAccountCreated", invitation, account.AccountId, assignmentId: assignment.AssignmentId);
        return new(invitation.InvitationId, account.AccountId, assignment.AssignmentId, created);
    }
    public Task<InvitationView> CancelAsync(Guid id, VersionRequest request, CancellationToken ct = default) => transactions.TransactionAsync(async cancel =>
    {
        var invitation = await GetAuthorizedAsync(id, "iam.access_invitations.manage", cancel);
        ScopeRules.Version(invitation.Version, request.Version);
        if (invitation.Status != AccessInvitationStatus.PENDING) throw new IamException("INVITATION_INVALID", ErrorKind.Conflict);
        var now = clock.GetUtcNow();
        if (!await store.CancelAsync(invitation, now, cancel)) throw new IamException("CONCURRENCY_CONFLICT", ErrorKind.Conflict);
        Event("AccessInvitationCancelled", invitation, Actor);
        return View(invitation) with { Status = "CANCELLED", CancelledAt = now, Version = invitation.Version + 1 };
    }, ct);
    public async Task<InvitationView> ResendAsync(Guid id, VersionRequest request, CancellationToken ct = default)
    {
        var result = await transactions.TransactionAsync(async cancel =>
        {
            var old = await GetAuthorizedAsync(id, "iam.access_invitations.manage", cancel);
            ScopeRules.Version(old.Version, request.Version);
            if (old.Status is not (AccessInvitationStatus.PENDING or AccessInvitationStatus.EXPIRED)) throw new IamException("INVITATION_INVALID", ErrorKind.Conflict);
            var now = clock.GetUtcNow();
            if (old.CreatedAt + options.ResendCooldown > now) throw new IamException("INVITATION_RESEND_COOLDOWN", ErrorKind.Conflict);
            var role = await delegation.ValidateAsync(Actor, current.SessionId, old.RoleId, Scope(old), cancel);
            if (await store.PendingAsync(old.InviteeEmail, old.RoleId, Scope(old), now, old.InvitationId, cancel)) throw new IamException("INVITATION_ALREADY_PENDING", ErrorKind.Conflict);
            if (!await store.CancelAsync(old, now, cancel)) throw new IamException("CONCURRENCY_CONFLICT", ErrorKind.Conflict);
            var token = tokens.Generate(); var invitation = New(old.InviteeEmail, old.RoleId, Scope(old), Actor, token.Hash, now);
            store.Add(invitation); Event("AccessInvitationResent", invitation, Actor, old.InvitationId);
            var inviter = await accounts.FindAccountAsync(Actor, cancel) ?? throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
            return new Delivery(invitation, inviter.DisplayName, role.Name, token.RawToken);
        }, ct);
        await DeliverAsync(result, ct); return View(result.Invitation);
    }
    public async Task<Page<InvitationView>> ListAsync(Scope target, AccessInvitationStatus? status, string? email, int page = 1, int size = 20, CancellationToken ct = default)
    {
        ScopeRules.Pagination(page, size);
        if (status.HasValue && !Enum.IsDefined(status.Value)) throw new IamException("INVALID_INVITATION_STATUS");
        await RequireAsync("iam.access_invitations.read", target, ct);
        return await store.ListAsync(target, status, email is null ? null : AccountValidation.Email(email), page, size, ct);
    }
    public async Task<InvitationView> GetAsync(Guid id, CancellationToken ct = default) => View(await GetAuthorizedAsync(id, "iam.access_invitations.read", ct));
    private async Task<AccessInvitation> GetAuthorizedAsync(Guid id, string permission, CancellationToken ct)
    {
        var invitation = await store.FindAsync(id, ct) ?? throw new IamException("INVITATION_NOT_FOUND", ErrorKind.NotFound);
        await RequireAsync(permission, Scope(invitation), ct, true); return invitation;
    }
    private async Task<Role> RevalidateAsync(AccessInvitation invitation, CancellationToken ct)
    {
        try { return await delegation.ValidateAsync(invitation.InviterAccountId, null, invitation.RoleId, Scope(invitation), ct); }
        catch (IamException) { throw new IamException("INVITATION_NO_LONGER_AUTHORIZED", ErrorKind.Forbidden); }
    }
    private void Usable(AccessInvitation invitation)
    {
        if (invitation.Status != AccessInvitationStatus.PENDING || invitation.ExpiresAt <= clock.GetUtcNow()) throw new IamException("INVITATION_INVALID");
    }
    private byte[] TokenHash(string token)
    {
        try { AccountValidation.Token(token); return tokens.Hash(token); }
        catch (IamException) { throw new IamException("INVITATION_INVALID"); }
    }
    private async Task<AccessInvitation> FindTokenAsync(string token, CancellationToken ct)
        => await store.FindAsync(TokenHash(token), ct) ?? throw new IamException("INVITATION_INVALID");
    private AccessInvitation New(string email, Guid role, Scope target, Guid inviter, byte[] hash, DateTimeOffset now) => new()
    {
        InvitationId = Guid.NewGuid(), InviterAccountId = inviter, InviteeEmail = email, RoleId = role,
        TargetScopeType = InvitationRules.Target(target.Type, target.Id ?? Guid.Empty), TargetScopeId = target.Id!.Value,
        TokenHash = hash, Status = AccessInvitationStatus.PENDING, ExpiresAt = now + options.Lifetime, CreatedAt = now
    };
    private void Event(string type, AccessInvitation invitation, Guid actor, Guid? previous = null, Guid? assignmentId = null)
    {
        var now = clock.GetUtcNow();
        accounts.AddEvent(new OutboxMessage { EventId = Guid.NewGuid(), EventType = type,
            AggregateType = type == "InvitedAccountCreated" ? "Account" : type == "RoleAssignmentGranted" ? "AccountRoleAssignment" : "AccessInvitation",
            AggregateId = type == "InvitedAccountCreated" ? actor : type == "RoleAssignmentGranted" ? assignmentId!.Value : invitation.InvitationId,
            PayloadVersion = 1, OccurredAt = now, Status = OutboxMessageStatus.PENDING,
            Payload = JsonSerializer.SerializeToDocument(new { invitationId = invitation.InvitationId, previousInvitationId = previous, inviterAccountId = invitation.InviterAccountId,
                actorAccountId = actor, acceptedByAccountId = assignmentId.HasValue ? (Guid?)actor : null, invitation.RoleId,
                targetScopeType = Scope(invitation).Type.ToString(), invitation.TargetScopeId, assignmentId, occurredAt = now }) });
    }
    private async Task DeliverAsync(Delivery delivery, CancellationToken ct)
    {
        try { await sender.SendInvitationAsync(delivery.Invitation.InvitationId, delivery.Invitation.InviteeEmail, delivery.Inviter, delivery.Role, Scope(delivery.Invitation).Type,
            delivery.Invitation.TargetScopeId, delivery.Token, delivery.Invitation.ExpiresAt, ct); }
        catch (Exception) { /* Committed invitation survives delivery failure; resend after cooldown. Provider exceptions may contain the token. */ }
    }
    private sealed class Delivery(AccessInvitation invitation, string inviter, string role, string token)
    {
        public AccessInvitation Invitation { get; } = invitation;
        public string Inviter { get; } = inviter;
        public string Role { get; } = role;
        public string Token { get; } = token;
        public override string ToString() => "[REDACTED]";
    }
}
