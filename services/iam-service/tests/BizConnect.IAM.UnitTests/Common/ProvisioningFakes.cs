using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.UnitTests.Common;

/// <summary>Provisioning transaction: runs the work directly and keeps the inbox records it is given.</summary>
public sealed class FakeLedger : IProvisioningLedger
{
    public readonly List<InboxMessage> Inbox = new();
    public int Saves { get; private set; }
    public Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);
    public Task<T> WithSavepointAsync<T>(Func<CancellationToken, Task<T>> effects, Func<Exception, CancellationToken, Task> recordFailure, CancellationToken ct) => effects(ct);
    public Task<InboxMessage?> InboxAsync(Guid eventId, CancellationToken ct) => Task.FromResult(Inbox.FirstOrDefault(m => m.EventId == eventId));
    public Task<IReadOnlyList<InboxMessage>> ProcessedForAggregateAsync(string eventType, Guid aggregateId, CancellationToken ct) =>
        Processed(eventType, m => m.AggregateId == aggregateId);
    public Task<IReadOnlyList<InboxMessage>> ProcessedForAccountAsync(string eventType, Guid accountId, CancellationToken ct) =>
        Processed(eventType, m => m.Payload.RootElement.TryGetProperty("accountId", out var id) && id.GetGuid() == accountId);
    private Task<IReadOnlyList<InboxMessage>> Processed(string eventType, Func<InboxMessage, bool> about) =>
        Task.FromResult<IReadOnlyList<InboxMessage>>(Inbox.Where(m => m.EventType == eventType && m.Status == InboxMessageStatus.PROCESSED && about(m)).ToList());
    public void AddInbox(InboxMessage message) => Inbox.Add(message);
    public Task SaveAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
}

/// <summary>Who holds which platform role; can mark one account as a Super Admin and read roles granted by <see cref="Grants"/>.</summary>
public sealed class FakeLookups : IProvisioningLookups
{
    public Guid? SuperAdmin { get; set; }
    public bool EmailTaken { get; set; }
    public bool HasAssignment { get; set; }
    public FakeRoleGrants? Grants { get; set; }
    public Task<bool> EmailTakenAsync(string normalizedEmail, Guid? exceptAccountId, CancellationToken ct) => Task.FromResult(EmailTaken);
    public Task<bool> HoldsSuperAdminAsync(Guid accountId, CancellationToken ct) => Task.FromResult(accountId == SuperAdmin);
    public Task<bool> IsEffectivePlatformSuperAdminAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(accountId == SuperAdmin);
    public Task<bool> HasActiveAssignmentAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(HasAssignment);
    public Task<AccountRoleAssignment?> ActiveCompanyOwnerAsync(Guid accountId, Guid companyId, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(Grants?.Active(accountId, "BUSINESS_OWNER", companyId));
    public Task<AccountRoleAssignment?> ActiveAssociationAdminAsync(Guid accountId, Guid tenantId, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(Grants?.Active(accountId, "ASSOCIATION_ADMIN", tenantId));
    public Task RevokeMfaFactorsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Trusted SYSTEM role grants: records every grant and revocation.</summary>
public sealed class FakeRoleGrants : ISystemRoleAssignmentService
{
    public readonly List<(SystemRoleGrant Grant, AccountRoleAssignment Assignment)> Granted = new();
    public readonly List<Guid> Revoked = new();

    public Task<AssignmentView> GrantAsync(SystemRoleGrant request, CancellationToken ct = default)
    {
        var assignment = new AccountRoleAssignment
        {
            AssignmentId = Guid.NewGuid(), AccountId = request.AccountId, RoleId = Guid.NewGuid(), TargetScopeType = request.TargetScopeType,
            TargetScopeId = request.TargetScopeId, Status = RoleAssignmentStatus.ACTIVE, GrantSourceType = request.Source,
            EffectiveFrom = FixedClock.T0, CreatedAt = FixedClock.T0
        };
        Granted.Add((request, assignment));
        return Task.FromResult(ScopeRules.View(assignment));
    }

    public Task RevokeAsync(Guid assignmentId, RoleGrantSourceType source, string? reason, CancellationToken ct = default)
    {
        Revoked.Add(assignmentId);
        foreach (var (_, assignment) in Granted.Where(g => g.Assignment.AssignmentId == assignmentId))
            assignment.Status = RoleAssignmentStatus.REVOKED;
        return Task.CompletedTask;
    }

    public AccountRoleAssignment? Active(Guid account, string role, Guid scope) => Granted
        .Where(g => g.Grant.AccountId == account && g.Grant.RoleCode == role && g.Grant.TargetScopeId == scope
            && g.Assignment.Status == RoleAssignmentStatus.ACTIVE)
        .Select(g => g.Assignment).FirstOrDefault();
}

public sealed class FakeWelcomeSender : IAdministratorWelcomeSender
{
    public string? LastEmail { get; private set; }
    public int Sent { get; private set; }
    public Task<bool> SendAdministratorWelcomeAsync(Guid requestId, Guid accountId, string email, string displayName, string password, CancellationToken ct)
    {
        LastEmail = email;
        Sent++;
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

    public Task<Guid[]> PermissionHoldersAsync(string permissionCode, Guid tenantId, DateTimeOffset now, int limit, CancellationToken ct) =>
        Task.FromResult(Holders.GetValueOrDefault((permissionCode, tenantId)) ?? []);
}
