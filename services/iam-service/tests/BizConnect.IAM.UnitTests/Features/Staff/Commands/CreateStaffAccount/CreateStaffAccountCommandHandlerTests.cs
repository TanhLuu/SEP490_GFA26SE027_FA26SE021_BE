using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff.Commands.CreateStaffAccount;

public sealed class CreateStaffAccountCommandHandlerTests
{
    public static readonly string[] Reserved = ["iam.permissions.read", "iam.roles.read", "iam.roles.manage",
        "iam.role_permissions.manage", "iam.role_assignments.read", "iam.role_assignments.manage"];

    private readonly AssociationWorld _w = new();

    [Fact]
    public async Task CreatesStaffWithTemporaryPasswordAndRole()
    {
        var result = await _w.CreateStaff();

        var account = _w.H.Accounts.Accounts[result.AccountId];
        Assert.Equal("staff@hiephoi.vn", account.Email);
        Assert.True(_w.H.Accounts.Credentials[result.AccountId].MustChangePassword);
        Assert.Equal("H:" + _w.H.StaffSender.LastPassword, _w.H.Accounts.Credentials[result.AccountId].PasswordHash);
        var assignment = _w.H.Rbac.Assignments.Single(a => a.AssignmentId == result.AssignmentId);
        Assert.Equal((_w.Editor.RoleId, ScopeType.TENANT, _w.Tenant), (assignment.RoleId, assignment.TargetScopeType, assignment.TargetScopeId!.Value));
        Assert.True(result.EmailSent);
    }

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

    [Fact]
    public Task EmailMustBeNew() => Expect.Failure(() => _w.CreateStaff("aa@hiephoi.vn"), "EMAIL_ALREADY_REGISTERED");

    [Fact]
    public Task OnlyOwnAssociation() => Expect.Failure(() => _w.CreateStaff(tenant: Guid.NewGuid()), "ASSOCIATION_ADMIN_REQUIRED");
}
