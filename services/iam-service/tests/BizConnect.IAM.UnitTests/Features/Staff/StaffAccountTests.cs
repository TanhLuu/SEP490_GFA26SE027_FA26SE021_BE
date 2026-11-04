using BizConnect.IAM.Application.Features.Authorization.Commands.RevokeRoleAssignment;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Staff.Commands.ReinstateStaff;
using BizConnect.IAM.Application.Features.Staff.Commands.ReissueTemporaryPassword;
using BizConnect.IAM.Application.Features.Staff.Queries.GetStaffAccount;
using BizConnect.IAM.Application.Features.Staff.Queries.ListStaffAccounts;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff;

public sealed class StaffAccountTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    private Task<StaffAccountResult> Reissue(Guid account, Guid? tenant = null) =>
        new ReissueTemporaryPasswordCommandHandler(H.Rbac, H.Accounts, H.Delegation(), _w.Staff, H.Hasher, H.Policy, H.Clock).Handle(new(account, _w.InTenant(tenant)), default);

    private Task Reinstate(Guid account) =>
        new ReinstateStaffCommandHandler(H.Rbac, H.Accounts, H.Delegation(), _w.Staff, H.Clock)
            .Handle(new(account, new ReinstateStaffRequest { RoleId = _w.Editor.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = _w.Tenant }), default);

    // FN-009-01 Create and view staff accounts
    [Fact, UnitCase("FN-009-01", "UTCID01", "N", Pre = "AA of T1; custom role CONTENT_EDITOR active", Input = "staff@hiephoi.vn with role CONTENT_EDITOR in T1",
        Return = "Account created; must change password; temporary password emailed", Log = "StaffAccountCreated")]
    public async Task FN009_01_UTCID01_CreatesStaff()
    {
        var result = await _w.CreateStaff();

        Assert.True(result.EmailSent);
        Assert.True(H.Accounts.Credentials[result.AccountId].MustChangePassword);
        Assert.NotNull(H.StaffSender.LastPassword);
    }

    [Fact, UnitCase("FN-009-01", "UTCID02", "A", Pre = "Email already has an account", Input = "aa@hiephoi.vn", Return = "Nothing created", Exception = "IamException EMAIL_ALREADY_REGISTERED")]
    public Task FN009_01_UTCID02_EmailMustBeNew() => Expect.Failure(() => _w.CreateStaff("aa@hiephoi.vn"), "EMAIL_ALREADY_REGISTERED");

    [Fact, UnitCase("FN-009-01", "UTCID03", "A", Pre = "Caller administers T1 only", Input = "staff for association T2", Return = "Nothing created",
        Exception = "IamException ASSOCIATION_ADMIN_REQUIRED")]
    public Task FN009_01_UTCID03_OnlyOwnAssociation() => Expect.Failure(() => _w.CreateStaff(tenant: Guid.NewGuid()), "ASSOCIATION_ADMIN_REQUIRED");

    [Fact, UnitCase("FN-009-01", "UTCID04", "A", Pre = "Role is INACTIVE", Input = "staff with that role", Return = "Nothing created", Exception = "IamException STAFF_ROLE_INVALID")]
    public Task FN009_01_UTCID04_RoleMustBeActive() =>
        Expect.Failure(() => _w.CreateStaff(role: H.Rbac.SeedCustom(_w.Tenant, "OLD_ROLE", RoleStatus.INACTIVE).RoleId), "STAFF_ROLE_INVALID");

    [Fact, UnitCase("FN-009-01", "UTCID05", "N", Pre = "Staff member created in T1", Input = "open the staff account", Return = "Awaiting first password; 1 role; CONTENT_EDITOR permissions")]
    public async Task FN009_01_UTCID05_ShowsStaffDetail()
    {
        var created = await _w.CreateStaff();

        var detail = await new GetStaffAccountQueryHandler(H.Rbac, H.Accounts, _w.Staff).Handle(new(created.AccountId, _w.InTenant()), default);

        Assert.True(detail.AwaitingFirstPassword);
        Assert.Single(detail.Assignments);
        Assert.Equal("COMMUNITY_CONTENT_MANAGE", Assert.Single(detail.Permissions).Code);
    }

    // FN-009-02 Manage staff access and reinstatement
    [Fact, UnitCase("FN-009-02", "UTCID01", "N", Pre = "Staff role ACTIVE", Input = "revoke with reason 'Nghỉ việc'", Return = "Role REVOKED", Log = "RoleAssignmentRevoked")]
    public async Task FN009_02_UTCID01_RevokesStaffAccess()
    {
        var created = await _w.CreateStaff();

        Assert.Equal("REVOKED", (await _w.RevokeAssignment(created.AssignmentId)).Status);
    }

    [Fact, UnitCase("FN-009-02", "UTCID02", "N", Pre = "Former staff of T1 (role REVOKED)", Input = "reinstate with CONTENT_EDITOR", Return = "New ACTIVE role", Log = "RoleAssignmentGranted")]
    public async Task FN009_02_UTCID02_ReinstatesFormerStaff()
    {
        var former = H.Accounts.Seed("former@hiephoi.vn");
        H.Rbac.Assign(former.AccountId, _w.Editor, ScopeType.TENANT, _w.Tenant, RoleAssignmentStatus.REVOKED);

        await Reinstate(former.AccountId);

        Assert.Contains(H.Rbac.Assignments, a => a.AccountId == former.AccountId && a.Status == RoleAssignmentStatus.ACTIVE);
    }

    [Fact, UnitCase("FN-009-02", "UTCID03", "A", Pre = "Account never worked for T1", Input = "reinstate", Return = "Nothing granted", Exception = "IamException STAFF_ACCOUNT_NOT_FOUND")]
    public Task FN009_02_UTCID03_OnlyFormerStaff() => Expect.Failure(() => Reinstate(H.Accounts.Seed("outsider@abc.vn").AccountId), "STAFF_ACCOUNT_NOT_FOUND");

    [Fact, UnitCase("FN-009-02", "UTCID04", "A", Pre = "Staff still has an ACTIVE role", Input = "reinstate", Return = "No duplicate", Exception = "IamException ROLE_ALREADY_ASSIGNED")]
    public async Task FN009_02_UTCID04_ActiveStaffIsNotDuplicated()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Reinstate(created.AccountId), "ROLE_ALREADY_ASSIGNED");
    }

    [Fact, UnitCase("FN-009-02", "UTCID05", "B", Pre = "T1 has 2 staff", Input = "page 1, size 1", Return = "1 item of at least 2")]
    public async Task FN009_02_UTCID05_StaffListIsPaged()
    {
        await _w.CreateStaff();
        await _w.CreateStaff("staff2@hiephoi.vn");

        var page = await new ListStaffAccountsQueryHandler(H.Rbac, _w.Staff).Handle(new(_w.InTenant(), null, 1, 1), default);

        Assert.Single(page.Items);
        Assert.True(page.Total >= 2);
    }

    // FN-009-03 Reissue temporary password
    [Fact, UnitCase("FN-009-03", "UTCID01", "N", Pre = "Staff never signed in", Input = "reissue", Return = "New temporary password emailed; credential version 2",
        Log = "StaffTemporaryPasswordReissued")]
    public async Task FN009_03_UTCID01_ReissuesTemporaryPassword()
    {
        var created = await _w.CreateStaff();
        var first = H.StaffSender.LastPassword;

        Assert.True((await Reissue(created.AccountId)).EmailSent);
        Assert.NotEqual(first, H.StaffSender.LastPassword);
        Assert.Equal(2, H.Accounts.Credentials[created.AccountId].CredentialVersion);
    }

    [Fact, UnitCase("FN-009-03", "UTCID02", "A", Pre = "Staff already set their own password", Input = "reissue", Return = "Unchanged", Exception = "IamException STAFF_ALREADY_ACTIVATED")]
    public async Task FN009_03_UTCID02_OnlyBeforeFirstSignIn()
    {
        var created = await _w.CreateStaff();
        H.Accounts.Credentials[created.AccountId].MustChangePassword = false;

        await Expect.Failure(() => Reissue(created.AccountId), "STAFF_ALREADY_ACTIVATED");
    }

    [Fact, UnitCase("FN-009-03", "UTCID03", "A", Pre = "Staff belongs to T1", Input = "reissue in association T2", Return = "Unchanged", Exception = "IamException STAFF_ACCOUNT_NOT_FOUND")]
    public async Task FN009_03_UTCID03_WrongAssociation()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Reissue(created.AccountId, Guid.NewGuid()), "STAFF_ACCOUNT_NOT_FOUND");
    }

    private Task<AssignmentView> Revoke(Guid assignment, string reason = "Nghỉ việc", long? version = 0) =>
        new RevokeRoleAssignmentCommandHandler(H.Rbac, _w.Roles(), H.Scopes, H.Clock).Handle(new(assignment, new RevokeRoleRequest { Reason = reason, Version = version }), default);

    [Fact, UnitCase("FN-009-02", "UTCID06", "A", Pre = "Staff role at version 0", Input = "revoke with version 1 (stale)", Return = "Role stays ACTIVE", Exception = "IamException CONCURRENCY_CONFLICT")]
    public async Task FN009_02_UTCID06_StaleRevokeIsRejected()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Revoke(created.AssignmentId, version: 1), "CONCURRENCY_CONFLICT");
    }

    [Fact, UnitCase("FN-009-02", "UTCID07", "B", Pre = "Staff role ACTIVE", Input = "revoke without version", Return = "Role stays ACTIVE", Exception = "IamException VERSION_REQUIRED")]
    public async Task FN009_02_UTCID07_RevokeNeedsVersion()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Revoke(created.AssignmentId, version: null), "VERSION_REQUIRED");
    }

    [Fact, UnitCase("FN-009-02", "UTCID08", "A", Pre = "No role assignment with this id", Input = "revoke it", Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public Task FN009_02_UTCID08_UnknownAssignment() => Expect.Failure(() => Revoke(Guid.NewGuid()), "RESOURCE_NOT_FOUND");

    [Fact, UnitCase("FN-009-02", "UTCID09", "B", Pre = "Staff role ACTIVE", Input = "reason of 501 characters (max 500)", Return = "Role stays ACTIVE", Exception = "IamException INVALID_REVOKE_REASON")]
    public async Task FN009_02_UTCID09_ReasonOver500IsRejected()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Revoke(created.AssignmentId, new string('r', 501)), "INVALID_REVOKE_REASON");
    }

    [Fact, UnitCase("FN-009-02", "UTCID10", "A", Pre = "Former staff; role OLD_ROLE is INACTIVE", Input = "reinstate with OLD_ROLE", Return = "Nothing granted", Exception = "IamException STAFF_ROLE_INVALID")]
    public Task FN009_02_UTCID10_ReinstateNeedsActiveRole()
    {
        var former = H.Accounts.Seed("former@hiephoi.vn");
        H.Rbac.Assign(former.AccountId, _w.Editor, ScopeType.TENANT, _w.Tenant, RoleAssignmentStatus.REVOKED);
        var inactive = H.Rbac.SeedCustom(_w.Tenant, "OLD_ROLE", RoleStatus.INACTIVE);
        return Expect.Failure(() => new ReinstateStaffCommandHandler(H.Rbac, H.Accounts, H.Delegation(), _w.Staff, H.Clock)
            .Handle(new(former.AccountId, new ReinstateStaffRequest { RoleId = inactive.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = _w.Tenant }), default), "STAFF_ROLE_INVALID");
    }

    [Fact, UnitCase("FN-009-02", "UTCID11", "B", Pre = "Staff list of T1", Input = "page 0", Return = "No list", Exception = "IamException INVALID_PAGINATION")]
    public Task FN009_02_UTCID11_PageZeroIsRejected() =>
        Expect.Failure(() => new ListStaffAccountsQueryHandler(H.Rbac, _w.Staff).Handle(new(_w.InTenant(), null, 0, 20), default), "INVALID_PAGINATION");

    [Fact, UnitCase("FN-009-03", "UTCID04", "A", Pre = "Staff created, then SUSPENDED", Input = "reissue", Return = "Unchanged", Exception = "IamException STAFF_ACCOUNT_NOT_FOUND")]
    public async Task FN009_03_UTCID04_SuspendedStaffGetsNoNewPassword()
    {
        var created = await _w.CreateStaff();
        H.Accounts.Accounts[created.AccountId].Status = AccountStatus.SUSPENDED;

        await Expect.Failure(() => Reissue(created.AccountId), "STAFF_ACCOUNT_NOT_FOUND");
    }

    [Fact, UnitCase("FN-009-03", "UTCID05", "A", Pre = "No account with this id", Input = "reissue", Return = "Nothing sent", Exception = "IamException STAFF_ACCOUNT_NOT_FOUND")]
    public Task FN009_03_UTCID05_UnknownAccount() => Expect.Failure(() => Reissue(Guid.NewGuid()), "STAFF_ACCOUNT_NOT_FOUND");
}
