using BizConnect.IAM.Application.Features.Authorization.Commands.UpdateRole;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Commands.UpdateRole;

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
    public Task BlankNameIsRejected() => Expect.Failure(() => Rename("   "), "INVALID_ROLE_NAME");
}
