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
/// <summary>EmailSent=false: the account exists but the temporary password was not accepted for delivery; reissue it.</summary>
public sealed record StaffAccountResult(Guid AccountId, Guid AssignmentId, bool EmailSent);

/// <summary>Association administrators create Staff accounts directly: IAM issues a temporary password, emails it after
/// commit and flags the credential so the first sign-in must replace it (PASSWORD_CHANGE_REQUIRED).</summary>
/// <remarks>Authority is the same as granting the CUSTOM role (live delegation and MFA). A temporary password can only be
/// reissued while the Staff member has never signed in with their own password, so an administrator cannot take over
/// an account that is in use.</remarks>
public sealed class StaffAccountService(IAuthorizationStore transactions, IAccountLifecycleStore accounts,
    StaffDelegationValidator delegation, ICurrentAccount current, IStaffWelcomeMessageSender sender,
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
