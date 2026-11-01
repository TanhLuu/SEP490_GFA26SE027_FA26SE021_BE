using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Integration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Infrastructure.Integration;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>Additional FN-008-02 cases so the function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class AdministrationTests
{
    [Fact, UnitCase("FN-008-02", "UTCID09", "A", Pre = "SA holds the permission but this session has not passed MFA", Input = "handover to new@abc.vn",
        Return = "Account unchanged", Exception = "IamException MFA_REQUIRED")]
    public async Task FN008_02_UTCID09_Handover_MfaRequired_Rejected()
    {
        _h.Authorization.DenyReason = "MFA_REQUIRED";
        var ex = await Assert.ThrowsAsync<IamException>(() => Handover().HandOverAsync(Guid.NewGuid(),
            new AccountHandoverRequest { Reason = "Nghi viec", Email = "new@abc.vn", DisplayName = "Nguoi moi", Version = 0 }, default));
        Assert.Equal("MFA_REQUIRED", ex.Code);
    }

    [Fact, UnitCase("FN-008-02", "UTCID10", "A", Pre = "ASSOCIATION_ADMIN role active", Input = "DOMAIN_EVENT grant to an account id that does not exist",
        Return = "No assignment", Exception = "IamException ACCOUNT_NOT_FOUND")]
    public async Task FN008_02_UTCID10_GrantUnknownAccount_NotFound()
    {
        _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.SystemRoles().GrantAsync(
            new SystemRoleGrant(Guid.NewGuid(), "ASSOCIATION_ADMIN", ScopeType.TENANT, Guid.NewGuid(), RoleGrantSourceType.DOMAIN_EVENT)));
        Assert.Equal("ACCOUNT_NOT_FOUND", ex.Code);
    }

    [Fact, UnitCase("FN-008-02", "UTCID11", "A", Pre = "No assignment with this id", Input = "DOMAIN_EVENT revoke random assignment id",
        Return = "Nothing revoked", Exception = "IamException RESOURCE_NOT_FOUND")]
    public async Task FN008_02_UTCID11_RevokeUnknownAssignment_NotFound()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.SystemRoles().RevokeAsync(Guid.NewGuid(), RoleGrantSourceType.DOMAIN_EVENT, "Ban giao"));
        Assert.Equal("RESOURCE_NOT_FOUND", ex.Code);
    }

    [Fact, UnitCase("FN-008-02", "UTCID12", "B", Pre = "Previous holder's assignment already REVOKED", Input = "DOMAIN_EVENT revoke again",
        Return = "No change; no new event (idempotent)")]
    public async Task FN008_02_UTCID12_RevokeAlreadyRevoked_Idempotent()
    {
        var role = _h.Rbac.SeedSystem("ASSOCIATION_ADMIN");
        var previous = _h.Accounts.Seed("old-admin@hiephoi.vn");
        var assignment = _h.Rbac.Assign(previous.AccountId, role, ScopeType.TENANT, Guid.NewGuid(), RoleAssignmentStatus.REVOKED);
        await _h.SystemRoles().RevokeAsync(assignment.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "Ban giao");
        Assert.DoesNotContain("SystemRoleAssignmentRevoked", _h.Accounts.EventTypes);
    }
}
