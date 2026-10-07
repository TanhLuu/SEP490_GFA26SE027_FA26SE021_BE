using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Invitations;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Abstractions;

/// <summary>Confidential post-commit invitation delivery. Transport failures must not log the token or persist it in events.</summary>
public interface IAccessInvitationMessageSender
{
    Task SendInvitationAsync(Guid invitationId, string email, string inviterDisplayName, string roleName, ScopeType type, Guid scopeId,
        string rawToken, DateTimeOffset expiresAt, CancellationToken ct);
}
/// <summary>Email-bound invitation persistence; acceptance/cancellation are conditional single-winner transitions.</summary>
public interface IAccessInvitationStore
{
    Task<AccessInvitation?> FindAsync(Guid id, CancellationToken ct);
    Task<AccessInvitation?> FindAsync(byte[] hash, CancellationToken ct);
    Task<bool> PendingAsync(string email, Guid roleId, Scope scope, DateTimeOffset now, Guid? excluding, CancellationToken ct);
    Task<bool> CancelAsync(AccessInvitation invitation, DateTimeOffset now, CancellationToken ct);
    Task<bool> ConsumeAsync(AccessInvitation invitation, Guid accountId, DateTimeOffset now, CancellationToken ct);
    Task<AccountRoleAssignment?> AcceptedAssignmentAsync(Guid invitationId, Guid accountId, CancellationToken ct);
    Task<Page<InvitationView>> ListAsync(Scope scope, AccessInvitationStatus? status, string? email, int page, int size, CancellationToken ct);
    void Add(AccessInvitation invitation);
}
/// <summary>Safe account projections for platform-authorized administration; excludes credential material.</summary>
public interface IAccountAdministrationStore
{
    Task<Page<AdminAccountView>> ListAsync(string? search, AccountStatus? status, AccountCreationSource? source, bool? verified, int page, int size, DateTimeOffset now, CancellationToken ct);
    Task<AdminAccountDetail?> DetailAsync(Guid id, DateTimeOffset now, CancellationToken ct);
    Task<int> ActiveSessionsAsync(Guid id, DateTimeOffset now, CancellationToken ct);
}
/// <summary>Prevents removing the last effective active verified Super Admin account.</summary>
/// <remarks>Caller must hold the RBAC transaction lock shared with grants, revocations and account state changes.
/// Counting outside that lock permits two administrators to concurrently disable the last two accounts.</remarks>
public interface ILastSuperAdminGuard
{
    Task<bool> HasUsableSuperAdminAsync(DateTimeOffset now, CancellationToken ct);
    Task EnsureCanDisableAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
}
