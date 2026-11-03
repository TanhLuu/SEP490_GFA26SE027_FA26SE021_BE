using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.UnitTests.Common;

/// <summary>Provisioning transaction: runs the work directly.</summary>
public sealed class FakeLedger : IProvisioningLedger
{
    public int Saves { get; private set; }
    public Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);
    public Task<T> WithSavepointAsync<T>(Func<CancellationToken, Task<T>> effects, Func<Exception, CancellationToken, Task> recordFailure, CancellationToken ct) => effects(ct);
    public Task<InboxMessage?> InboxAsync(Guid eventId, CancellationToken ct) => Task.FromResult<InboxMessage?>(null);
    public Task<IReadOnlyList<InboxMessage>> ProcessedAsync(string eventType, CancellationToken ct) => Task.FromResult<IReadOnlyList<InboxMessage>>([]);
    public void AddInbox(InboxMessage message) { }
    public Task SaveAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
}

/// <summary>Who holds which platform role; can mark one account as a Super Admin.</summary>
public sealed class FakeLookups : IProvisioningLookups
{
    public Guid? SuperAdmin { get; set; }
    public Task<bool> EmailTakenAsync(string normalizedEmail, Guid? exceptAccountId, CancellationToken ct) => Task.FromResult(false);
    public Task<bool> HoldsSuperAdminAsync(Guid accountId, CancellationToken ct) => Task.FromResult(accountId == SuperAdmin);
    public Task<bool> IsEffectivePlatformSuperAdminAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(accountId == SuperAdmin);
    public Task<bool> HasActiveAssignmentAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(false);
    public Task<AccountRoleAssignment?> ActiveCompanyOwnerAsync(Guid accountId, Guid companyId, DateTimeOffset now, CancellationToken ct) => Task.FromResult<AccountRoleAssignment?>(null);
    public Task<AccountRoleAssignment?> ActiveAssociationAdminAsync(Guid accountId, Guid tenantId, DateTimeOffset now, CancellationToken ct) => Task.FromResult<AccountRoleAssignment?>(null);
    public Task RevokeMfaFactorsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) => Task.CompletedTask;
}

public sealed class FakeWelcomeSender : IAdministratorWelcomeSender
{
    public string? LastEmail { get; private set; }
    public Task<bool> SendAdministratorWelcomeAsync(Guid requestId, Guid accountId, string email, string displayName, string password, CancellationToken ct)
    {
        LastEmail = email;
        return Task.FromResult(true);
    }
}

/// <summary>Current holders per (role, scope id); records the last role asked for.</summary>
public sealed class FakeRoleHolders : IRoleHolderReader
{
    public readonly Dictionary<(string Role, Guid? Scope), Guid[]> Holders = new();
    public (string Role, ScopeType Scope, Guid? Id)? Asked { get; private set; }

    public Task<Guid[]> ActiveHoldersAsync(string roleCode, ScopeType scope, Guid? scopeId, DateTimeOffset now, int limit, CancellationToken ct)
    {
        Asked = (roleCode, scope, scopeId);
        return Task.FromResult(Holders.GetValueOrDefault((roleCode, scopeId)) ?? []);
    }
}
