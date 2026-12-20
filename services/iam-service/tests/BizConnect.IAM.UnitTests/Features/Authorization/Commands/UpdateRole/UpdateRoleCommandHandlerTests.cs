using BizConnect.IAM.Application.Features.Authorization.Commands.UpdateRole;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Commands.UpdateRole;

/// <summary>
/// Validate the name length and association-level uniqueness while allowing the role to keep its own name.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateRoleCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;
    private Guid Editor => _w.Editor.RoleId;

    private Task<RoleView> Rename(string name) => new UpdateRoleCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(Editor, new UpdateRoleRequest { Name = name, Version = 0 }), default);

    [Fact]
    public Task NameOver150IsRejected() => Expect.Failure(() => Rename(new string('n', 151)), "INVALID_ROLE_NAME");

    [Fact]
    public async Task RenamesRoleAtBoundaryLength()
    {
        var view = await Rename(new string('n', 150));
        Assert.Equal(150, view.Name.Length);
    }

    [Fact]
    public async Task RenamingToAnotherRolesNameIsRefused()
    {
        var other = H.Rbac.SeedCustom(_w.Tenant, "EVENT_STAFF");
        other.Name = "Nhân sự sự kiện";

        await Expect.Failure(() => Rename("nhân sự SỰ KIỆN"), "ROLE_NAME_ALREADY_EXISTS");
        Assert.Equal("Bien tap noi dung", _w.Editor.Name);
    }

    [Fact]
    public async Task KeepingItsOwnNameIsAllowed() => Assert.Equal("Bien tap noi dung", (await Rename("Bien tap noi dung")).Name);

    [Fact]
    public Task BlankNameIsRejected() => Expect.Failure(() => Rename("   "), "INVALID_ROLE_NAME");
}
