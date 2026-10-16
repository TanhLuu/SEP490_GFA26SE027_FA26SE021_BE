using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Features.Staff;

public sealed class CreateStaffAccountRequest
{
    public string Email { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string? Phone { get; init; }
    public Guid RoleId { get; init; }
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
}
public sealed class StaffScopeRequest
{
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
}
public sealed class ReinstateStaffRequest
{
    public Guid RoleId { get; init; }
    public ScopeType TargetScopeType { get; init; }
    public Guid TargetScopeId { get; init; }
}
/// <summary>EmailSent=false: the account exists but the temporary password was not accepted for delivery; reissue it.</summary>
public sealed record StaffAccountResult(Guid AccountId, Guid AssignmentId, bool EmailSent);
/// <summary>One Staff member as their association sees them. AwaitingFirstPassword: still on the emailed temporary password.
/// Assignments: their roles in this scope, oldest first; Permissions: what the current (or last) role allows.</summary>
public sealed record StaffAccountDetail(Guid AccountId, string DisplayName, string Email, string? Phone, string AccountStatus,
    DateTimeOffset CreatedAt, string? CreatedByName, bool AwaitingFirstPassword, DateTimeOffset? LastSignInAt,
    IReadOnlyList<AssignmentView> Assignments, IReadOnlyList<PermissionView> Permissions);

/// <summary>Association administrators create Staff accounts directly: IAM issues a temporary password, emails it after
/// commit and flags the credential so the first sign-in must replace it (PASSWORD_CHANGE_REQUIRED).</summary>
/// <remarks>Authority is the same as granting the CUSTOM role (live delegation and MFA). A temporary password can only be
/// reissued while the Staff member has never signed in with their own password, so an administrator cannot take over
/// an account that is in use.</remarks>
public sealed class StaffAccountService(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    StaffDelegationValidator delegation, IScopedAuthorizationService authorization, ICurrentAccount current, IStaffWelcomeMessageSender sender,
    IPasswordHasher passwords, PasswordPolicy policy, TimeProvider clock)
{
    private Guid Actor => current.IsAuthenticated ? current.AccountId : throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);

    public async Task<StaffAccountResult> CreateAsync(CreateStaffAccountRequest request, CancellationToken ct = default)
    {
        var email = AccountValidation.Email(request.Email);
        var profile = AccountValidation.Profile(request.DisplayName, request.Phone);
        var target = new Scope(request.TargetScopeType, request.TargetScopeId);
        var password = TemporaryPassword.Generate(policy);
        var hash = passwords.HashPassword(password);
        var created = await transactions.TransactionAsync(async cancel =>
        {
            var role = await delegation.ValidateAsync(Actor, current.SessionId, request.RoleId, target, cancel);
            // Never attach Staff authority to, or replace the credential of, someone who already has an account.
            if (await accounts.FindByEmailAsync(email, cancel) is not null) throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
            var creator = await accounts.FindAccountAsync(Actor, cancel) ?? throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
            var now = clock.GetUtcNow();
            var account = new Account { AccountId = Guid.NewGuid(), Email = email, DisplayName = profile.DisplayName, Phone = profile.Phone,
                Status = AccountStatus.ACTIVE, EmailVerifiedAt = now, CreationSource = AccountCreationSource.INVITATION,
                CreatedByAccountId = Actor, StatusChangedAt = now, CreatedAt = now, UpdatedAt = now };
            accounts.AddRegistration(account, new() { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
                new() { AccountId = account.AccountId, PasswordHash = hash, Algorithm = passwords.Algorithm, PasswordChangedAt = now,
                    CredentialVersion = 1, MustChangePassword = true });
            var assignment = RoleManagementService.NewAssignment(account.AccountId, role.RoleId, target, now, null,
                RoleGrantSourceType.MANUAL, null, now);
            transactions.Add(assignment);
            Event("StaffAccountCreated", "Account", account.AccountId, account.AccountId, role.RoleId, target, assignment.AssignmentId, now);
            Event("RoleAssignmentGranted", "AccountRoleAssignment", assignment.AssignmentId, account.AccountId, role.RoleId, target,
                assignment.AssignmentId, now);
            return new Issued(account, assignment.AssignmentId, role.Name, creator.DisplayName);
        }, ct);
        return new(created.Account.AccountId, created.AssignmentId, await DeliverAsync(created, password, ct));
    }

    public async Task<StaffAccountResult> ReissueTemporaryPasswordAsync(Guid accountId, StaffScopeRequest request, CancellationToken ct = default)
    {
        var target = new Scope(request.TargetScopeType, request.TargetScopeId);
        var password = TemporaryPassword.Generate(policy);
        var hash = passwords.HashPassword(password);
        var issued = await transactions.TransactionAsync(async cancel =>
        {
            var assignment = await transactions.ActiveAssignmentAsync(accountId, cancel);
            // Unknown accounts and Staff of another scope are indistinguishable from "not found".
            if (assignment is null || assignment.TargetScopeType != target.Type || assignment.TargetScopeId != target.Id)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var role = await delegation.ValidateAsync(Actor, current.SessionId, assignment.RoleId, target, cancel);
            var account = await accounts.LockAccountAsync(accountId, cancel) ?? throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var credential = await accounts.CredentialAsync(accountId, cancel);
            var state = await accounts.SecurityAsync(accountId, cancel);
            if (account.Status != AccountStatus.ACTIVE || credential is null || state is null)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            if (!credential.MustChangePassword) throw new IamException("STAFF_ALREADY_ACTIVATED", ErrorKind.Conflict);
            var creator = await accounts.FindAccountAsync(Actor, cancel) ?? throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
            var now = clock.GetUtcNow();
            credential.PasswordHash = hash; credential.Algorithm = passwords.Algorithm; credential.PasswordChangedAt = now;
            credential.CredentialVersion = checked(credential.CredentialVersion + 1);
            state.SecurityStamp = Guid.NewGuid(); state.UpdatedAt = account.UpdatedAt = now;
            await accounts.RevokeSessionsAsync(accountId, "TEMPORARY_PASSWORD_REISSUED", now, cancel);
            Event("StaffTemporaryPasswordReissued", "Account", accountId, accountId, role.RoleId, target, assignment.AssignmentId, now);
            return new Issued(account, assignment.AssignmentId, role.Name, creator.DisplayName);
        }, ct);
        return new(accountId, issued.AssignmentId, await DeliverAsync(issued, password, ct));
    }

    /// <summary>One row per person who holds or held a role in the scope: their newest assignment, current Staff first.</summary>
    public async Task<Page<AssignmentView>> ListAsync(StaffScopeRequest request, RoleAssignmentStatus? status, int page, int size,
        CancellationToken ct = default)
    {
        ScopeRules.Pagination(page, size);
        if (status.HasValue && !Enum.IsDefined(status.Value)) throw new IamException("INVALID_ASSIGNMENT_STATUS");
        var scope = await RequireReadAsync(request, ct);
        return await transactions.AssignmentsAsync(scope, null, null, status, page, size, ct, latestPerAccount: true);
    }

    /// <summary>Gives a role again to someone whose authority in this association was revoked or expired.</summary>
    /// <remarks>Only former Staff of the same scope qualify (anyone else is "not found"), so an administrator can never pull an
    /// unrelated account into the association. Delegation, MFA and the one-active-assignment rule are those of a new grant.</remarks>
    public Task<AssignmentView> ReinstateAsync(Guid accountId, ReinstateStaffRequest request, CancellationToken ct = default)
        => transactions.TransactionAsync(async cancel =>
        {
            var target = new Scope(request.TargetScopeType, request.TargetScopeId);
            var role = await delegation.ValidateAsync(Actor, current.SessionId, request.RoleId, target, cancel);
            if ((await transactions.AssignmentsAsync(target, accountId, null, null, 1, 1, cancel)).Total == 0)
                throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            var account = await accounts.LockAccountAsync(accountId, cancel) ?? throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
            if (account.Status != AccountStatus.ACTIVE) throw new IamException("ACCOUNT_NOT_ELIGIBLE");
            var now = clock.GetUtcNow();
            await ActiveRoleAssignmentPolicy.CheckAsync(transactions, accountId, now, cancel);
            var assignment = RoleManagementService.NewAssignment(accountId, role.RoleId, target, now, null, RoleGrantSourceType.MANUAL, null, now);
            transactions.Add(assignment);
            Event("RoleAssignmentGranted", "AccountRoleAssignment", assignment.AssignmentId, accountId, role.RoleId, target, assignment.AssignmentId, now);
            return ScopeRules.View(assignment) with { AccountName = account.DisplayName, RoleName = role.Name };
        }, ct);

    private async Task<Scope> RequireReadAsync(StaffScopeRequest request, CancellationToken ct)
    {
        var scope = new Scope(request.TargetScopeType, request.TargetScopeId);
        ScopeRules.Validate(scope);
        var decision = await authorization.AuthorizeAsync(Actor, current.SessionId, "iam.role_assignments.read", scope, ct);
        if (!decision.Allowed)
            throw new IamException(decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", ErrorKind.Forbidden);
        return scope;
    }

    public async Task<StaffAccountDetail> DetailAsync(Guid accountId, StaffScopeRequest request, CancellationToken ct = default)
    {
        var scope = await RequireReadAsync(request, ct);
        // Only people who hold or held a role in this scope are its Staff; anyone else is "not found".
        var history = await transactions.AssignmentsAsync(scope, accountId, null, null, 1, 100, ct);
        var account = history.Items.Count == 0 ? null : await accounts.FindAccountAsync(accountId, ct);
        if (account is null) throw new IamException("STAFF_ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        var credential = await accounts.CredentialAsync(accountId, ct);
        var security = await accounts.SecurityAsync(accountId, ct);
        var creator = account.CreatedByAccountId is { } creatorId ? await accounts.FindAccountAsync(creatorId, ct) : null;
        var role = history.Items.LastOrDefault(a => a.Status == nameof(RoleAssignmentStatus.ACTIVE)) ?? history.Items[^1];
        return new(account.AccountId, account.DisplayName, account.Email, account.Phone, account.Status.Canonical().ToString(),
            account.CreatedAt, creator?.DisplayName, credential?.MustChangePassword == true, security?.LastSuccessfulLoginAt,
            history.Items, await transactions.RolePermissionsAsync(role.RoleId, ct));
    }

    private async Task<bool> DeliverAsync(Issued issued, string password, CancellationToken ct)
    {
        try
        {
            return await sender.SendStaffWelcomeAsync(Guid.NewGuid(), issued.Account.AccountId, issued.Account.Email,
                issued.Account.DisplayName, issued.RoleName, issued.CreatorName, password, ct);
        }
        catch (Exception) { return false; /* Provider exceptions may echo the password; the account stays and can be reissued. */ }
    }
    private void Event(string type, string aggregateType, Guid aggregateId, Guid accountId, Guid roleId, Scope target, Guid assignmentId,
        DateTimeOffset now) => accounts.AddEvent(new OutboxMessage { EventId = Guid.NewGuid(), EventType = type,
            AggregateType = aggregateType, AggregateId = aggregateId, PayloadVersion = 1, OccurredAt = now, Status = OutboxMessageStatus.PENDING,
            Payload = JsonSerializer.SerializeToDocument(new { accountId, actorAccountId = Actor, roleId, targetScopeType = target.Type.ToString(),
                targetScopeId = target.Id, assignmentId, occurredAt = now }) });
    private sealed record Issued(Account Account, Guid AssignmentId, string RoleName, string CreatorName);
}
