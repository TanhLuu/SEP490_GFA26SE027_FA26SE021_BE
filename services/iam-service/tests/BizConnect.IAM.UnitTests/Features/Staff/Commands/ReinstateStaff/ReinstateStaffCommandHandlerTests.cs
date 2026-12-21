using BizConnect.IAM.Application.Features.Staff.Commands.ReinstateStaff;
using BizConnect.IAM.Application.Features.Staff;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Staff.Commands.ReinstateStaff;

/// <summary>
/// Only former staff may regain access and the replacement role must grant permissions.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ReinstateStaffCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    private Task Reinstate(Guid account, Guid? roleId = null) =>
        new ReinstateStaffCommandHandler(H.Rbac, H.Accounts, H.Delegation(), _w.Staff, H.Clock)
            .Handle(new(account, new ReinstateStaffRequest { RoleId = roleId ?? _w.Editor.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = _w.Tenant }), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task CannotReinstateWithEmptyRole()
    {
        var created = await _w.CreateStaff();
        await _w.RevokeAssignment(created.AssignmentId);
        var empty = H.Rbac.SeedCustom(_w.Tenant, "EMPTY");
        await Expect.Failure(() => Reinstate(created.AccountId, empty.RoleId), "STAFF_ROLE_EMPTY");
        Assert.Null(await H.Rbac.ActiveAssignmentAsync(created.AccountId, default));
    }

    [Trait("Type", "A")]
    [Fact]
    public Task OnlyFormerStaff() => Expect.Failure(() => Reinstate(H.Accounts.Seed("outsider@abc.vn").AccountId), "STAFF_ACCOUNT_NOT_FOUND");

    [Trait("Type", "A")]
    [Fact]
    public async Task ActiveStaffIsNotDuplicated()
    {
        var created = await _w.CreateStaff();

        await Expect.Failure(() => Reinstate(created.AccountId), "ROLE_ALREADY_ASSIGNED");
    }
}
