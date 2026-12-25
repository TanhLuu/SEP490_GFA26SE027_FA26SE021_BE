using BizConnect.IAM.Domain.Entities;

namespace BizConnect.IAM.Application.Abstractions;

/// <summary>Transaction and Inbox evidence for commands other services send to provision or revoke access.</summary>
public interface IProvisioningLedger
{
    /// <summary>Runs the work in one transaction holding the shared RBAC lock; commits when it returns.</summary>
    Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct);
    /// <summary>Runs effects after a savepoint. On failure the effects roll back, the change tracker is cleared, the
    /// failure evidence is recorded and the transaction commits before the exception is rethrown.</summary>
    Task<T> WithSavepointAsync<T>(Func<CancellationToken, Task<T>> effects, Func<Exception, CancellationToken, Task> recordFailure,
        CancellationToken ct);
    Task<InboxMessage?> InboxAsync(Guid eventId, CancellationToken ct);
    /// <summary>Processed commands of this type about one aggregate (a company or a tenant).</summary>
    Task<IReadOnlyList<InboxMessage>> ProcessedForAggregateAsync(string eventType, Guid aggregateId, CancellationToken ct);
    /// <summary>Processed commands of this type whose payload names this account (<c>accountId</c>).</summary>
    Task<IReadOnlyList<InboxMessage>> ProcessedForAccountAsync(string eventType, Guid accountId, CancellationToken ct);
    void AddInbox(InboxMessage message);
    Task SaveAsync(CancellationToken ct);
}

/// <summary>Reads the provisioning commands need about accounts and their system role assignments.</summary>
public interface IProvisioningLookups
{
    Task<bool> EmailTakenAsync(string normalizedEmail, Guid? exceptAccountId, CancellationToken ct);
    /// <summary>The account holds an active, unrevoked SUPER_ADMIN assignment.</summary>
    Task<bool> HoldsSuperAdminAsync(Guid accountId, CancellationToken ct);
    /// <summary>The account is a currently effective platform SUPER_ADMIN.</summary>
    Task<bool> IsEffectivePlatformSuperAdminAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
    Task<bool> HasActiveAssignmentAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
    Task<AccountRoleAssignment?> ActiveCompanyOwnerAsync(Guid accountId, Guid companyId, DateTimeOffset now, CancellationToken ct);
    Task<AccountRoleAssignment?> ActiveAssociationAdminAsync(Guid accountId, Guid tenantId, DateTimeOffset now, CancellationToken ct);
    Task RevokeMfaFactorsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct);
}

/// <summary>Delivers the temporary password of a new administrator, a handed-over account or a reset second factor; false when
/// the provider did not accept it.</summary>
public interface IAdministratorWelcomeSender
{
    Task<bool> SendAdministratorWelcomeAsync(Guid requestId, Guid accountId, string email, string displayName, string password, CancellationToken ct);
    Task<bool> SendAccountHandoverAsync(Guid requestId, Guid accountId, string email, string displayName, string password, CancellationToken ct);
    Task<bool> SendMfaResetAsync(Guid requestId, Guid accountId, string email, string displayName, string password, CancellationToken ct);
}
