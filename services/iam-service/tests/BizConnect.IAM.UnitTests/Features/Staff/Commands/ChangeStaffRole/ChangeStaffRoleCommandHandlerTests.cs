using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Application.Features.Staff.Commands.ChangeStaffRole;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff.Commands.ChangeStaffRole;

/// <summary>
/// Replace only the expected assignment in the current association. A stale tab cannot change a newer
/// assignment.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ChangeStaffRoleCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;
    private readonly Role _events;

    public ChangeStaffRoleCommandHandlerTests()
    {
        _events = H.Rbac.SeedCustom(_w.Tenant, "EVENT_STAFF", permissions: "COMMUNITY_EVENT_MANAGE");
        _events.Name = "Nhân sự sự kiện";
    }

    private Task<AssignmentView> Change(Guid account, Guid role, long? version = 0, Guid? assignmentId = null) =>
        new ChangeStaffRoleCommandHandler(H.Rbac, H.Accounts, H.Delegation(), _w.Staff, H.Clock).Handle(new(account,
            new ChangeStaffRoleRequest
            {
                AssignmentId = assignmentId ?? H.Rbac.Assignments.Single(a => a.AccountId == account && a.Status == RoleAssignmentStatus.ACTIVE).AssignmentId,
                RoleId = role, TargetScopeType = ScopeType.TENANT, TargetScopeId = _w.Tenant, Version = version
            }), default);

    [Fact]
    public async Task MovesStaffToTheNewRoleInOneStep()
    {
        var created = await _w.CreateStaff();

        var result = await Change(created.AccountId, _events.RoleId);

        var old = H.Rbac.Assignments.Single(a => a.AssignmentId == created.AssignmentId);
        Assert.Equal((RoleAssignmentStatus.REVOKED, "Đổi sang vai trò Nhân sự sự kiện"), (old.Status, old.RevokeReason));
        Assert.Equal((_events.RoleId, "ACTIVE", old.RevokedAt!.Value), (result.RoleId, result.Status, result.EffectiveFrom));
        Assert.Single(H.Rbac.Assignments, a => a.AccountId == created.AccountId && a.Status == RoleAssignmentStatus.ACTIVE);
    }

    [Fact]
    public async Task OldTabCannotReplaceANewAssignmentWithTheSameVersion()
    {
        var created = await _w.CreateStaff();
        var changed = await Change(created.AccountId, _events.RoleId);
        Assert.Equal(0, changed.Version);

        await Expect.Failure(() => Change(created.AccountId, _w.Editor.RoleId, assignmentId: created.AssignmentId), "CONCURRENCY_CONFLICT");
        Assert.Equal(changed.AssignmentId, H.Rbac.Assignments.Single(a => a.AccountId == created.AccountId && a.Status == RoleAssignmentStatus.ACTIVE).AssignmentId);
    }

    [Fact]
    public async Task EmptyRoleKeepsTheCurrentAssignment()
    {
        var created = await _w.CreateStaff();
        var empty = H.Rbac.SeedCustom(_w.Tenant, "EMPTY");
        await Expect.Failure(() => Change(created.AccountId, empty.RoleId), "STAFF_ROLE_EMPTY");
        Assert.Equal(RoleAssignmentStatus.ACTIVE, H.Rbac.Assignments.Single(a => a.AssignmentId == created.AssignmentId).Status);
    }

    [Fact]
    public async Task SameRoleIsRefused()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Change(created.AccountId, _w.Editor.RoleId), "STAFF_ROLE_UNCHANGED");
    }

    [Fact]
    public async Task StoppedRoleKeepsTheCurrentOne()
    {
        var created = await _w.CreateStaff();
        _events.Status = RoleStatus.INACTIVE;

        await Expect.Failure(() => Change(created.AccountId, _events.RoleId), "STAFF_ROLE_INVALID");
        Assert.Equal(RoleAssignmentStatus.ACTIVE, H.Rbac.Assignments.Single(a => a.AssignmentId == created.AssignmentId).Status);
    }

    [Fact]
    public async Task StaleVersionIsRejected()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Change(created.AccountId, _events.RoleId, 7), "CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task AssociationAdminIsNotStaff() =>
        await Expect.Failure(() => Change(_w.Admin.AccountId, _events.RoleId), "STAFF_ACCOUNT_NOT_FOUND");

    [Fact]
    public async Task StaffOfAnotherAssociationIsNotFound()
    {
        var created = await _w.CreateStaff();
        H.Rbac.Assignments.Single(a => a.AssignmentId == created.AssignmentId).TargetScopeId = Guid.NewGuid();

        await Expect.Failure(() => Change(created.AccountId, _events.RoleId), "STAFF_ACCOUNT_NOT_FOUND");
    }
}
