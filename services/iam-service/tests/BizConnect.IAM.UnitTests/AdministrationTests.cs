using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Administration.Queries.ListCompanyOwners;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Application.Features.Administration.Commands.HandOverAccount;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>FN-007 Super Admin account administration, FN-008 representative/administrator handover.</summary>
public sealed partial class AdministrationTests
{
    private static readonly Scope Platform = new(ScopeType.PLATFORM, null);
    private readonly IamHarness _h = new();
    private readonly FakeCurrent _sa;

    public AdministrationTests()
    {
        var admin = _h.Accounts.Seed("sa@bizconnect.test");
        _sa = new FakeCurrent(admin.AccountId, Guid.NewGuid());
    }

    private void Grant(params string[] permissions) { foreach (var p in permissions) _h.Authorization.Allow(p, Platform); }

    // FN-007-01 Look up account list and details
    [Fact, UnitCase("FN-007-01", "UTCID01", "N", Pre = "SA holds iam.accounts.read; 3 accounts exist", Input = "search=null; page=1; size=20",
        Return = "Page with 3 accounts")]
    public async Task FN007_01_UTCID01_List_AllAccounts()
    {
        Grant("iam.accounts.read");
        _h.Accounts.Seed("a@bizconnect.test");
        _h.Accounts.Seed("b@bizconnect.test", status: AccountStatus.SUSPENDED);
        var page = await _h.Administration(_sa).ListAsync();
        Assert.Equal(3, page.Total);
    }

    [Fact, UnitCase("FN-007-01", "UTCID02", "N", Pre = "SA holds iam.accounts.read", Input = "status=SUSPENDED",
        Return = "Only suspended accounts")]
    public async Task FN007_01_UTCID02_List_FilterByStatus()
    {
        Grant("iam.accounts.read");
        _h.Accounts.Seed("b@bizconnect.test", status: AccountStatus.SUSPENDED);
        var page = await _h.Administration(_sa).ListAsync(status: AccountStatus.SUSPENDED);
        Assert.Equal("SUSPENDED", Assert.Single(page.Items).Status);
    }

    [Fact, UnitCase("FN-007-01", "UTCID03", "A", Pre = "Actor lacks iam.accounts.read", Input = "list accounts",
        Return = "No data", Exception = "IamException FORBIDDEN")]
    public async Task FN007_01_UTCID03_List_WithoutPermission_Forbidden()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).ListAsync());
        Assert.Equal("FORBIDDEN", ex.Code);
    }

    [Fact, UnitCase("FN-007-01", "UTCID04", "B", Pre = "SA holds iam.accounts.read", Input = "search of 321 characters (max 320)",
        Return = "No data", Exception = "IamException INVALID_ACCOUNT_FILTER")]
    public async Task FN007_01_UTCID04_List_SearchTooLong_Rejected()
    {
        Grant("iam.accounts.read");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).ListAsync(search: new string('a', 321)));
        Assert.Equal("INVALID_ACCOUNT_FILTER", ex.Code);
    }

    [Fact, UnitCase("FN-007-01", "UTCID05", "A", Pre = "SA holds iam.accounts.read", Input = "detail of an unknown account id",
        Return = "No detail", Exception = "IamException ACCOUNT_NOT_FOUND")]
    public async Task FN007_01_UTCID05_Detail_Unknown_NotFound()
    {
        Grant("iam.accounts.read");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).GetAsync(Guid.NewGuid()));
        Assert.Equal("ACCOUNT_NOT_FOUND", ex.Code);
    }

    // FN-007-02 Suspend, reactivate or deactivate an account
    [Fact, UnitCase("FN-007-02", "UTCID01", "N", Pre = "SA holds iam.accounts.manage; target ACTIVE, version 0", Input = "action=suspend; reason=Vi pham dieu khoan; version=0",
        Return = "Status SUSPENDED; sessions revoked", Log = "AccountSuspended")]
    public async Task FN007_02_UTCID01_Suspend_ActiveAccount()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test");
        var view = await _h.Administration(_sa).ChangeStateAsync(target.AccountId, "suspend", new AdminActionRequest { Reason = "Vi pham dieu khoan", Version = 0 });
        Assert.Equal("SUSPENDED", view.Status);
        Assert.Contains(target.AccountId, _h.Accounts.SessionRevocations);
        Assert.Contains("AccountSuspended", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-007-02", "UTCID02", "N", Pre = "Target SUSPENDED with FailedLoginCount=3", Input = "action=reactivate; reason=Da xac minh; version=0",
        Return = "Status ACTIVE; failure counter reset", Log = "AccountReactivated")]
    public async Task FN007_02_UTCID02_Reactivate_SuspendedAccount()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test", status: AccountStatus.SUSPENDED);
        _h.Accounts.States[target.AccountId].FailedLoginCount = 3;
        var view = await _h.Administration(_sa).ChangeStateAsync(target.AccountId, "reactivate", new AdminActionRequest { Reason = "Da xac minh", Version = 0 });
        Assert.Equal("ACTIVE", view.Status);
        Assert.Equal(0, _h.Accounts.States[target.AccountId].FailedLoginCount);
    }

    [Fact, UnitCase("FN-007-02", "UTCID03", "A", Pre = "Target DEACTIVATED", Input = "action=suspend",
        Return = "Status unchanged", Exception = "IamException INVALID_ACCOUNT_STATE_TRANSITION")]
    public async Task FN007_02_UTCID03_Suspend_Deactivated_InvalidTransition()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test", status: AccountStatus.DEACTIVATED);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).ChangeStateAsync(target.AccountId, "suspend",
            new AdminActionRequest { Reason = "x", Version = 0 }));
        Assert.Equal("INVALID_ACCOUNT_STATE_TRANSITION", ex.Code);
    }

    [Fact, UnitCase("FN-007-02", "UTCID04", "A", Pre = "Target ACTIVE", Input = "action=suspend; reason='' (empty)",
        Return = "Status unchanged", Exception = "IamException ADMIN_REASON_REQUIRED")]
    public async Task FN007_02_UTCID04_Suspend_WithoutReason_Rejected()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).ChangeStateAsync(target.AccountId, "suspend",
            new AdminActionRequest { Reason = " ", Version = 0 }));
        Assert.Equal("ADMIN_REASON_REQUIRED", ex.Code);
    }

    [Fact, UnitCase("FN-007-02", "UTCID05", "A", Pre = "SA targets own account", Input = "action=deactivate on self",
        Return = "Status unchanged", Exception = "IamException CANNOT_CHANGE_OWN_ADMIN_STATE")]
    public async Task FN007_02_UTCID05_DeactivateSelf_Rejected()
    {
        Grant("iam.accounts.manage");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).ChangeStateAsync(_sa.AccountId, "deactivate",
            new AdminActionRequest { Reason = "x", Version = 0 }));
        Assert.Equal("CANNOT_CHANGE_OWN_ADMIN_STATE", ex.Code);
    }

    [Fact, UnitCase("FN-007-02", "UTCID06", "A", Pre = "Target is the last usable Super Admin", Input = "action=suspend",
        Return = "Status unchanged", Exception = "IamException LAST_SUPER_ADMIN")]
    public async Task FN007_02_UTCID06_SuspendLastSuperAdmin_Rejected()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("sa2@bizconnect.test");
        _h.LastAdmin.LastAdmin = target.AccountId;
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).ChangeStateAsync(target.AccountId, "suspend",
            new AdminActionRequest { Reason = "x", Version = 0 }));
        Assert.Equal("LAST_SUPER_ADMIN", ex.Code);
    }

    [Fact, UnitCase("FN-007-02", "UTCID07", "B", Pre = "Target version is 0", Input = "version=1 (stale client copy)",
        Return = "Status unchanged", Exception = "IamException CONCURRENCY_CONFLICT")]
    public async Task FN007_02_UTCID07_StaleVersion_Conflict()
    {
        Grant("iam.accounts.manage");
        var target = _h.Accounts.Seed("user@bizconnect.test");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).ChangeStateAsync(target.AccountId, "suspend",
            new AdminActionRequest { Reason = "x", Version = 1 }));
        Assert.Equal("CONCURRENCY_CONFLICT", ex.Code);
    }

    // FN-007-03 Revoke account sessions by administrative authority
    [Fact, UnitCase("FN-007-03", "UTCID01", "N", Pre = "SA holds iam.sessions.force_revoke; target has 2 active sessions", Input = "reason=Nghi lo tai khoan",
        Return = "RevokedSessionCount=2", Log = "AccountSessionsForceRevoked")]
    public async Task FN007_03_UTCID01_ForceRevoke_RevokesSessions()
    {
        Grant("iam.sessions.force_revoke");
        var target = _h.Accounts.Seed("user@bizconnect.test");
        var result = await _h.Administration(_sa).ForceRevokeAsync(target.AccountId, new AdminActionRequest { Reason = "Nghi lo tai khoan" });
        Assert.Equal(2, result.RevokedSessionCount);
        Assert.Contains(target.AccountId, _h.Accounts.SessionRevocations);
        Assert.Contains("AccountSessionsForceRevoked", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-007-03", "UTCID02", "A", Pre = "Actor lacks iam.sessions.force_revoke", Input = "force revoke",
        Return = "No revocation", Exception = "IamException FORBIDDEN")]
    public async Task FN007_03_UTCID02_ForceRevoke_WithoutPermission_Forbidden()
    {
        var target = _h.Accounts.Seed("user@bizconnect.test");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).ForceRevokeAsync(target.AccountId, new AdminActionRequest { Reason = "x" }));
        Assert.Equal("FORBIDDEN", ex.Code);
        Assert.Empty(_h.Accounts.SessionRevocations);
    }

    [Fact, UnitCase("FN-007-03", "UTCID03", "B", Pre = "SA holds permission", Input = "reason of 501 characters (max 500)",
        Return = "No revocation", Exception = "IamException INVALID_REVOKE_REASON")]
    public async Task FN007_03_UTCID03_ForceRevoke_ReasonTooLong_Rejected()
    {
        Grant("iam.sessions.force_revoke");
        var target = _h.Accounts.Seed("user@bizconnect.test");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Administration(_sa).ForceRevokeAsync(target.AccountId,
            new AdminActionRequest { Reason = new string('r', 501) }));
        Assert.Equal("INVALID_REVOKE_REASON", ex.Code);
    }

    // FN-008-01 Look up current representative and administrator
    private ListCompanyOwnersQueryHandler Owners(FakeOwnerLookup lookup) => new(lookup, _h.Authorization, _sa);

    [Fact, UnitCase("FN-008-01", "UTCID01", "N", Pre = "SA holds iam.accounts.read; company C1 has one owner", Input = "companyId=C1",
        Return = "Owner contact with email and status ACTIVE")]
    public async Task FN008_01_UTCID01_ListOwners_ReturnsContacts()
    {
        Grant("iam.accounts.read");
        var company = Guid.NewGuid();
        var lookup = new FakeOwnerLookup();
        lookup.Owners[company] = [new CompanyOwnerAccount(Guid.NewGuid(), "ceo@abc.vn", "Pham Van D", "0901234567", "ACTIVE", null)];
        var owners = await Owners(lookup).Handle(new ListCompanyOwnersQuery(company), default);
        Assert.Equal("ceo@abc.vn", Assert.Single(owners).Email);
    }

    [Fact, UnitCase("FN-008-01", "UTCID02", "A", Pre = "Actor lacks iam.accounts.read", Input = "companyId=C1",
        Return = "No data", Exception = "IamException FORBIDDEN")]
    public async Task FN008_01_UTCID02_ListOwners_WithoutPermission_Forbidden()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => Owners(new FakeOwnerLookup()).Handle(new ListCompanyOwnersQuery(Guid.NewGuid()), default));
        Assert.Equal("FORBIDDEN", ex.Code);
    }

    [Fact, UnitCase("FN-008-01", "UTCID03", "B", Pre = "SA holds iam.accounts.read", Input = "companyId=00000000-0000-0000-0000-000000000000",
        Return = "No data", Exception = "IamException INVALID_COMPANY_ID")]
    public async Task FN008_01_UTCID03_ListOwners_EmptyCompanyId_Rejected()
    {
        Grant("iam.accounts.read");
        var ex = await Assert.ThrowsAsync<IamException>(() => Owners(new FakeOwnerLookup()).Handle(new ListCompanyOwnersQuery(Guid.Empty), default));
        Assert.Equal("INVALID_COMPANY_ID", ex.Code);
    }

    // FN-008-02 Hand over the responsible account
    private sealed class HandoverHandlers(HandOverAccountCommandHandler handler)
    {
        public Task<AccountHandoverResult> HandOverAsync(Guid id, AccountHandoverRequest request, CancellationToken ct) =>
            handler.Handle(new(id, request), ct);
    }
    private HandoverHandlers Handover() => new(new(null!, null!, _h.Accounts, new FakeAdminStore(_h.Accounts), _h.Hasher, _h.Policy,
        null!, _h.Authorization, _sa, _h.Lifecycle().Actions, _h.Clock));

    [Fact, UnitCase("FN-008-02", "UTCID01", "A", Pre = "Actor lacks iam.accounts.manage", Input = "handover to new@abc.vn",
        Return = "Account unchanged", Exception = "IamException FORBIDDEN")]
    public async Task FN008_02_UTCID01_Handover_WithoutPermission_Forbidden()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => Handover().HandOverAsync(Guid.NewGuid(),
            new AccountHandoverRequest { Reason = "Nghi viec", Email = "new@abc.vn", DisplayName = "Nguoi moi", Version = 0 }, default));
        Assert.Equal("FORBIDDEN", ex.Code);
    }

    [Fact, UnitCase("FN-008-02", "UTCID02", "A", Pre = "SA holds iam.accounts.manage", Input = "handover with empty reason",
        Return = "Account unchanged", Exception = "IamException ADMIN_REASON_REQUIRED")]
    public async Task FN008_02_UTCID02_Handover_WithoutReason_Rejected()
    {
        Grant("iam.accounts.manage");
        var ex = await Assert.ThrowsAsync<IamException>(() => Handover().HandOverAsync(Guid.NewGuid(),
            new AccountHandoverRequest { Reason = "", Email = "new@abc.vn", DisplayName = "Nguoi moi", Version = 0 }, default));
        Assert.Equal("ADMIN_REASON_REQUIRED", ex.Code);
    }

    [Fact, UnitCase("FN-008-02", "UTCID03", "A", Pre = "SA holds iam.accounts.manage", Input = "handover of the SA's own account",
        Return = "Account unchanged", Exception = "IamException CANNOT_CHANGE_OWN_ADMIN_STATE")]
    public async Task FN008_02_UTCID03_Handover_Self_Rejected()
    {
        Grant("iam.accounts.manage");
        var ex = await Assert.ThrowsAsync<IamException>(() => Handover().HandOverAsync(_sa.AccountId,
            new AccountHandoverRequest { Reason = "x", Email = "new@abc.vn", DisplayName = "Nguoi moi", Version = 0 }, default));
        Assert.Equal("CANNOT_CHANGE_OWN_ADMIN_STATE", ex.Code);
    }

    [Fact, UnitCase("FN-008-02", "UTCID04", "A", Pre = "SA holds iam.accounts.manage", Input = "email=not-an-email",
        Return = "Account unchanged", Exception = "IamException INVALID_EMAIL")]
    public async Task FN008_02_UTCID04_Handover_InvalidEmail_Rejected()
    {
        Grant("iam.accounts.manage");
        var ex = await Assert.ThrowsAsync<IamException>(() => Handover().HandOverAsync(Guid.NewGuid(),
            new AccountHandoverRequest { Reason = "x", Email = "not-an-email", DisplayName = "Nguoi moi", Version = 0 }, default));
        Assert.Equal("INVALID_EMAIL", ex.Code);
    }

    [Fact, UnitCase("FN-008-02", "UTCID05", "N", Pre = "New AA account ACTIVE and verified; ASSOCIATION_ADMIN role active", Input = "DOMAIN_EVENT grant ASSOCIATION_ADMIN on tenant T1",
        Return = "Assignment ACTIVE; new holder's sessions revoked", Log = "SystemRoleAssignmentGranted")]
    public async Task FN008_02_UTCID05_GrantAssociationAdmin_ToNewHolder()
    {
        _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var holder = _h.Accounts.Seed("new-admin@hiephoi.vn");
        var tenant = Guid.NewGuid();
        var view = await _h.SystemRoles().GrantAsync(new SystemRoleGrant(holder.AccountId, "ASSOCIATION_ADMIN", ScopeType.TENANT, tenant, RoleGrantSourceType.DOMAIN_EVENT));
        Assert.Equal("ACTIVE", view.Status);
        Assert.Contains(holder.AccountId, _h.Accounts.SessionRevocations);
        Assert.Contains("SystemRoleAssignmentGranted", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-008-02", "UTCID06", "A", Pre = "Target account PENDING_VERIFICATION", Input = "DOMAIN_EVENT grant ASSOCIATION_ADMIN",
        Return = "No assignment", Exception = "IamException ACCOUNT_NOT_ELIGIBLE")]
    public async Task FN008_02_UTCID06_GrantToUnverified_Rejected()
    {
        _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var holder = _h.Accounts.Seed("pending@hiephoi.vn", status: AccountStatus.PENDING_VERIFICATION, verified: false);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.SystemRoles().GrantAsync(
            new SystemRoleGrant(holder.AccountId, "ASSOCIATION_ADMIN", ScopeType.TENANT, Guid.NewGuid(), RoleGrantSourceType.DOMAIN_EVENT)));
        Assert.Equal("ACCOUNT_NOT_ELIGIBLE", ex.Code);
    }

    [Fact, UnitCase("FN-008-02", "UTCID07", "A", Pre = "ASSOCIATION_ADMIN role active", Input = "grant ASSOCIATION_ADMIN with scope COMPANY",
        Return = "No assignment", Exception = "IamException INVALID_SYSTEM_ROLE_SCOPE")]
    public async Task FN008_02_UTCID07_GrantWrongScope_Rejected()
    {
        _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var holder = _h.Accounts.Seed("new-admin@hiephoi.vn");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.SystemRoles().GrantAsync(
            new SystemRoleGrant(holder.AccountId, "ASSOCIATION_ADMIN", ScopeType.COMPANY, Guid.NewGuid(), RoleGrantSourceType.DOMAIN_EVENT)));
        Assert.Equal("INVALID_SYSTEM_ROLE_SCOPE", ex.Code);
    }

    [Fact, UnitCase("FN-008-02", "UTCID08", "N", Pre = "Previous holder has ACTIVE ASSOCIATION_ADMIN assignment", Input = "DOMAIN_EVENT revoke; reason=Ban giao",
        Return = "Assignment REVOKED", Log = "SystemRoleAssignmentRevoked")]
    public async Task FN008_02_UTCID08_RevokePreviousHolder()
    {
        var role = _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var previous = _h.Accounts.Seed("old-admin@hiephoi.vn");
        var assignment = _h.Rbac.Assign(previous.AccountId, role, ScopeType.TENANT, Guid.NewGuid());
        await _h.SystemRoles().RevokeAsync(assignment.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "Ban giao");
        Assert.Equal(RoleAssignmentStatus.REVOKED, assignment.Status);
        Assert.Contains("SystemRoleAssignmentRevoked", _h.Accounts.EventTypes);
    }
}
