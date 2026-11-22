using BizConnect.IAM.Application.Features.Authorization.Queries.GetRole;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.GetRole;

public sealed class GetRoleQueryHandlerTests
{
    private readonly AssociationWorld _w = new();
    private Guid Editor => _w.Editor.RoleId;

    [Fact]
    public async Task OpensRole()
    {
        var role = await new GetRoleQueryHandler(_w.Roles()).Handle(new(Editor), default);

        Assert.Equal("CONTENT_EDITOR", role.Code);
        Assert.Equal("CUSTOM", role.RoleType);
    }
}
