using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Application.Abstractions;

/// <summary>Confidential post-commit delivery of a new Association Staff account's temporary password. The password is
/// never logged or persisted in events; false means it was not accepted for delivery.</summary>
public interface IStaffWelcomeMessageSender
{
    Task<bool> SendStaffWelcomeAsync(Guid requestId, Guid accountId, string email, string displayName, string roleName,
        string creatorDisplayName, string temporaryPassword, CancellationToken ct);
}
/// <summary>Safe account projections for platform-authorized administration; excludes credential material.</summary>
public interface IAccountAdministrationStore
{
    Task<Page<AdminAccountView>> ListAsync(string? search, AccountStatus? status, AccountCreationSource? source, bool? verified, int page, int size, DateTimeOffset now, CancellationToken ct);
    Task<AdminAccountDetail?> DetailAsync(Guid id, DateTimeOffset now, CancellationToken ct);
    Task<int> ActiveSessionsAsync(Guid id, DateTimeOffset now, CancellationToken ct);
    /// <summary>Administrator actions on the account, newest first; null when the account does not exist.</summary>
    Task<IReadOnlyList<AccountStatusHistoryEntry>?> StatusHistoryAsync(Guid id, int limit, CancellationToken ct);
}
/// <summary>Prevents removing the last effective active verified Super Admin account.</summary>
/// <remarks>Caller must hold the RBAC transaction lock shared with grants, revocations and account state changes.
/// Counting outside that lock permits two administrators to concurrently disable the last two accounts.</remarks>
public interface ILastSuperAdminGuard
{
    Task<bool> HasUsableSuperAdminAsync(DateTimeOffset now, CancellationToken ct);
    Task<bool> HasAnySuperAdminAssignmentAsync(CancellationToken ct);
    Task EnsureCanDisableAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
}
