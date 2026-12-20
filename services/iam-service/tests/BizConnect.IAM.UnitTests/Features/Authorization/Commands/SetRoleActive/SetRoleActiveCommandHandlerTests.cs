using BizConnect.IAM.Application.Features.Authorization.Commands.SetRoleActive;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Commands.SetRoleActive;

/// <summary>
/// An active staff assignment prevents role deactivation. Revoked assignments do not block it.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SetRoleActiveCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;
    private Guid Editor => _w.Editor.RoleId;

    private Task<RoleView> SetActive(Guid role, bool active, long? version = 0) =>
        new SetRoleActiveCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(role, new VersionRequest { Version = version }, active), default);

    [Fact]
    public async Task Deactivates() => Assert.Equal("INACTIVE", (await SetActive(Editor, false)).Status);

    [Fact]
    public async Task ReactivatesInactiveRole()
    {
        await SetActive(Editor, false, 0);
        Assert.Equal("ACTIVE", (await SetActive(Editor, true, 0)).Status);
    }

    [Fact]
    public async Task RoleStillHeldByStaffCannotBeStopped()
    {
        await _w.CreateStaff();

        await Expect.Failure(() => SetActive(Editor, false), "ROLE_IN_USE");
        Assert.Equal(BizConnect.IAM.Domain.Enums.RoleStatus.ACTIVE, _w.Editor.Status);
    }

    [Fact]
    public async Task RoleWhoseStaffWereRevokedCanBeStopped()
    {
        var created = await _w.CreateStaff();
        await _w.RevokeAssignment(created.AssignmentId);

        Assert.Equal("INACTIVE", (await SetActive(Editor, false)).Status);
    }

    [Fact]
    public Task StaleVersionIsRejected() =>
        Expect.Failure(() => SetActive(Editor, false, 99), "CONCURRENCY_CONFLICT");
}
