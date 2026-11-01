using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>Additional FN-009/FN-010-01 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class StaffAndRoleTests
{
    private static async Task<string> Code(Func<Task> action) => (await Assert.ThrowsAsync<IamException>(action)).Code;
    private StaffScopeRequest InTenant(Guid? tenant = null) => new() { TargetScopeType = ScopeType.TENANT, TargetScopeId = tenant ?? _tenant };
    private ReinstateStaffRequest Reinstate(Guid? role = null) => new() { RoleId = role ?? _editor.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant };

    // FN-009-01
    [Fact, UnitCase("FN-009-01", "UTCID06", "A", Pre = "AA of T1", Input = "email='staff-at-hiephoi' (invalid)",
        Return = "No account", Exception = "IamException INVALID_EMAIL")]
    public async Task FN009_01_UTCID06_CreateStaff_InvalidEmail_Rejected()
    {
        Assert.Equal("INVALID_EMAIL", await Code(() => _h.Staff(_aa).CreateAsync(Staff("staff-at-hiephoi"))));
        Assert.Single(_h.Accounts.Accounts);
    }

    [Fact, UnitCase("FN-009-01", "UTCID07", "B", Pre = "AA of T1", Input = "displayName of 151 characters (max 150)",
        Return = "No account", Exception = "IamException INVALID_DISPLAY_NAME")]
    public async Task FN009_01_UTCID07_CreateStaff_NameTooLong_Rejected()
    {
        var request = new CreateStaffAccountRequest { Email = "staff@hiephoi.vn", DisplayName = new string('n', 151), RoleId = _editor.RoleId,
            TargetScopeType = ScopeType.TENANT, TargetScopeId = _tenant };
        Assert.Equal("INVALID_DISPLAY_NAME", await Code(() => _h.Staff(_aa).CreateAsync(request)));
    }

    // FN-009-02
    [Fact, UnitCase("FN-009-02", "UTCID06", "A", Pre = "Staff assignment version 0", Input = "revoke with version=1 (stale)",
        Return = "Assignment stays ACTIVE", Exception = "IamException CONCURRENCY_CONFLICT")]
    public async Task FN009_02_UTCID06_Revoke_StaleVersion_Conflict()
    {
        var created = await _h.Staff(_aa).CreateAsync(Staff());
        Assert.Equal("CONCURRENCY_CONFLICT", await Code(() => _h.Roles(_aa).RevokeAsync(created.AssignmentId, new RevokeRoleRequest { Reason = "x", Version = 1 })));
    }

    [Fact, UnitCase("FN-009-02", "UTCID07", "B", Pre = "Staff assignment ACTIVE", Input = "revoke without version",
        Return = "Assignment stays ACTIVE", Exception = "IamException VERSION_REQUIRED")]
    public async Task FN009_02_UTCID07_Revoke_NoVersion_Rejected()
    {
        var created = await _h.Staff(_aa).CreateAsync(Staff());
        Assert.Equal("VERSION_REQUIRED", await Code(() => _h.Roles(_aa).RevokeAsync(created.AssignmentId, new RevokeRoleRequest { Reason = "x" })));
    }

    [Fact, UnitCase("FN-009-02", "UTCID08", "A", Pre = "No assignment with this id", Input = "revoke random assignment id",
        Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public async Task FN009_02_UTCID08_Revoke_Unknown_NotFound()
        => Assert.Equal("RESOURCE_NOT_FOUND", await Code(() => _h.Roles(_aa).RevokeAsync(Guid.NewGuid(), new RevokeRoleRequest { Reason = "x", Version = 0 })));

    [Fact, UnitCase("FN-009-02", "UTCID09", "B", Pre = "Staff assignment ACTIVE", Input = "reason of 501 characters (max 500)",
        Return = "Assignment stays ACTIVE", Exception = "IamException INVALID_REVOKE_REASON")]
    public async Task FN009_02_UTCID09_Revoke_ReasonTooLong_Rejected()
    {
        var created = await _h.Staff(_aa).CreateAsync(Staff());
        Assert.Equal("INVALID_REVOKE_REASON", await Code(() => _h.Roles(_aa).RevokeAsync(created.AssignmentId, new RevokeRoleRequest { Reason = new string('r', 501), Version = 0 })));
    }

    [Fact, UnitCase("FN-009-02", "UTCID10", "B", Pre = "Assignment already REVOKED (version 0)", Input = "revoke again; version=0",
        Return = "REVOKED view; no new event (idempotent)")]
    public async Task FN009_02_UTCID10_Revoke_AlreadyRevoked_Idempotent()
    {
        var former = _h.Accounts.Seed("former@hiephoi.vn");
        var assignment = _h.Rbac.Assign(former.AccountId, _editor, ScopeType.TENANT, _tenant, RoleAssignmentStatus.REVOKED);
        var view = await _h.Roles(_aa).RevokeAsync(assignment.AssignmentId, new RevokeRoleRequest { Reason = "x", Version = 0 });
        Assert.Equal("REVOKED", view.Status);
        Assert.DoesNotContain("RoleAssignmentRevoked", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-009-02", "UTCID11", "A", Pre = "Former staff of T1 whose account is SUSPENDED", Input = "reinstate",
        Return = "No assignment", Exception = "IamException ACCOUNT_NOT_ELIGIBLE")]
    public async Task FN009_02_UTCID11_Reinstate_SuspendedAccount_Rejected()
    {
        var former = _h.Accounts.Seed("former@hiephoi.vn", status: AccountStatus.SUSPENDED);
        _h.Rbac.Assign(former.AccountId, _editor, ScopeType.TENANT, _tenant, RoleAssignmentStatus.REVOKED);
        Assert.Equal("ACCOUNT_NOT_ELIGIBLE", await Code(() => _h.Staff(_aa).ReinstateAsync(former.AccountId, Reinstate())));
    }

    [Fact, UnitCase("FN-009-02", "UTCID12", "A", Pre = "Role OLD_ROLE is INACTIVE", Input = "reinstate former staff with OLD_ROLE",
        Return = "No assignment", Exception = "IamException STAFF_ROLE_INVALID")]
    public async Task FN009_02_UTCID12_Reinstate_InactiveRole_Rejected()
    {
        var former = _h.Accounts.Seed("former@hiephoi.vn");
        _h.Rbac.Assign(former.AccountId, _editor, ScopeType.TENANT, _tenant, RoleAssignmentStatus.REVOKED);
        var inactive = _h.Rbac.SeedCustom(_tenant, "OLD_ROLE", RoleStatus.INACTIVE);
        Assert.Equal("STAFF_ROLE_INVALID", await Code(() => _h.Staff(_aa).ReinstateAsync(former.AccountId, Reinstate(inactive.RoleId))));
    }

    [Fact, UnitCase("FN-009-02", "UTCID13", "B", Pre = "Staff list of T1", Input = "page=0; size=20",
        Return = "No list", Exception = "IamException INVALID_PAGINATION")]
    public async Task FN009_02_UTCID13_List_PageZero_Rejected()
        => Assert.Equal("INVALID_PAGINATION", await Code(() => _h.Staff(_aa).ListAsync(InTenant(), null, 0, 20)));

    [Fact, UnitCase("FN-009-02", "UTCID14", "A", Pre = "Staff list of T1", Input = "status filter value 99 (undefined)",
        Return = "No list", Exception = "IamException INVALID_ASSIGNMENT_STATUS")]
    public async Task FN009_02_UTCID14_List_UndefinedStatus_Rejected()
        => Assert.Equal("INVALID_ASSIGNMENT_STATUS", await Code(() => _h.Staff(_aa).ListAsync(InTenant(), (RoleAssignmentStatus)99, 1, 20)));

    [Fact, UnitCase("FN-009-02", "UTCID15", "A", Pre = "Actor has no read permission on T2", Input = "list staff of TENANT T2",
        Return = "No list", Exception = "IamException FORBIDDEN")]
    public async Task FN009_02_UTCID15_List_OtherTenant_Forbidden()
        => Assert.Equal("FORBIDDEN", await Code(() => _h.Staff(_aa).ListAsync(InTenant(Guid.NewGuid()), null, 1, 20)));

    // FN-009-03
    [Fact, UnitCase("FN-009-03", "UTCID05", "A", Pre = "Staff created in T1, then SUSPENDED", Input = "reissue",
        Return = "Password unchanged", Exception = "IamException STAFF_ACCOUNT_NOT_FOUND")]
    public async Task FN009_03_UTCID05_Reissue_Suspended_NotFound()
    {
        var service = _h.Staff(_aa);
        var created = await service.CreateAsync(Staff());
        _h.Accounts.Accounts[created.AccountId].Status = AccountStatus.SUSPENDED;
        Assert.Equal("STAFF_ACCOUNT_NOT_FOUND", await Code(() => service.ReissueTemporaryPasswordAsync(created.AccountId, InTenant())));
    }

    [Fact, UnitCase("FN-009-03", "UTCID06", "A", Pre = "No account with this id", Input = "reissue for random account id",
        Return = "Nothing sent", Exception = "IamException STAFF_ACCOUNT_NOT_FOUND")]
    public async Task FN009_03_UTCID06_Reissue_Unknown_NotFound()
        => Assert.Equal("STAFF_ACCOUNT_NOT_FOUND", await Code(() => _h.Staff(_aa).ReissueTemporaryPasswordAsync(Guid.NewGuid(), InTenant())));

    [Fact, UnitCase("FN-009-03", "UTCID07", "N", Pre = "Staff not yet activated", Input = "reissue twice",
        Return = "Credential version 3; latest password emailed")]
    public async Task FN009_03_UTCID07_Reissue_Twice_IncrementsVersion()
    {
        var service = _h.Staff(_aa);
        var created = await service.CreateAsync(Staff());
        await service.ReissueTemporaryPasswordAsync(created.AccountId, InTenant());
        var second = _h.StaffSender.LastPassword;
        await service.ReissueTemporaryPasswordAsync(created.AccountId, InTenant());
        Assert.Equal(3, _h.Accounts.Credentials[created.AccountId].CredentialVersion);
        Assert.NotEqual(second, _h.StaffSender.LastPassword);
    }

    [Fact, UnitCase("FN-009-03", "UTCID08", "A", Pre = "Staff of T1; caller not signed in", Input = "reissue",
        Return = "Nothing sent", Exception = "IamException UNAUTHORIZED")]
    public async Task FN009_03_UTCID08_Reissue_Unauthenticated_Rejected()
    {
        var created = await _h.Staff(_aa).CreateAsync(Staff());
        var anonymous = new FakeCurrent(_aa.AccountId, _aa.SessionId, authenticated: false);
        Assert.Equal("UNAUTHORIZED", await Code(() => _h.Staff(anonymous).ReissueTemporaryPasswordAsync(created.AccountId, InTenant())));
    }

    // FN-010-01
    [Fact, UnitCase("FN-010-01", "UTCID06", "A", Pre = "AA of T1", Input = "owner scope PLATFORM",
        Return = "No role", Exception = "IamException INVALID_ROLE_OWNER_SCOPE")]
    public async Task FN010_01_UTCID06_CreateRole_PlatformOwner_Rejected()
        => Assert.Equal("INVALID_ROLE_OWNER_SCOPE", await Code(() => _h.Roles(_aa).CreateAsync(
            new CreateRoleRequest { Name = "Role", OwnerScopeType = OwnerScopeType.PLATFORM })));
}
