using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff.Commands.CreateStaffAccount;

/// <summary>
/// Create the account with a temporary password and an eligible role. Reject duplicate email or unusable
/// roles.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateStaffAccountCommandHandlerTests
{
    public static readonly string[] Reserved = ["iam.permissions.read", "iam.roles.read", "iam.roles.manage",
        "iam.role_permissions.manage", "iam.role_assignments.read", "iam.role_assignments.manage"];

    private readonly AssociationWorld _w = new();

    [Trait("Type", "A")]
    [Fact]
    public async Task EmptyRoleDoesNotCreateAnAccount()
    {
        var empty = _w.H.Rbac.SeedCustom(_w.Tenant, "EMPTY");
        var before = _w.H.Accounts.Accounts.Count;
        await Expect.Failure(() => _w.CreateStaff(role: empty.RoleId), "STAFF_ROLE_EMPTY");
        Assert.Equal(before, _w.H.Accounts.Accounts.Count);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task CreatesStaffWithTemporaryPasswordAndRole()
    {
        var result = await _w.CreateStaff();

        var account = _w.H.Accounts.Accounts[result.AccountId];
        Assert.Equal("staff@hiephoi.vn", account.Email);
        Assert.True(_w.H.Accounts.Credentials[result.AccountId].MustChangePassword);
        Assert.Equal("H:" + _w.H.StaffSender.LastPassword, _w.H.Accounts.Credentials[result.AccountId].PasswordHash);
        Assert.Equal(16, _w.H.StaffSender.LastPassword!.Length);
        var assignment = _w.H.Rbac.Assignments.Single(a => a.AssignmentId == result.AssignmentId);
        Assert.Equal((_w.Editor.RoleId, ScopeType.TENANT, _w.Tenant), (assignment.RoleId, assignment.TargetScopeType, assignment.TargetScopeId!.Value));
        Assert.True(result.EmailSent);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RoleWithAdministrationGrantsIsRejected()
    {
        foreach (var code in Reserved)
        {
            var w = new AssociationWorld();
            w.H.Rbac.RolePermissionCodes[w.Editor.RoleId].Add(code);

            await Expect.Failure(() => w.CreateStaff(), "PERMISSION_NOT_ASSIGNABLE");
            Assert.Empty(w.H.Accounts.Events);
        }
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AdminCannotCreateStaffInAnotherTenant()
    {
        var before = _w.H.Accounts.Accounts.Count;
        await Expect.Failure(() => _w.CreateStaff(tenant: Guid.NewGuid()), "ASSOCIATION_ADMIN_REQUIRED");
        Assert.Equal(before, _w.H.Accounts.Accounts.Count);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AdminCannotDelegateMissingContentPermission()
    {
        var w = new AssociationWorld(grantContentPermission: false);
        var before = w.H.Accounts.Accounts.Count;
        await Expect.Failure(() => w.CreateStaff(), "FORBIDDEN");
        Assert.Equal(before, w.H.Accounts.Accounts.Count);
        Assert.Null(w.H.StaffSender.LastPassword);
    }
}
