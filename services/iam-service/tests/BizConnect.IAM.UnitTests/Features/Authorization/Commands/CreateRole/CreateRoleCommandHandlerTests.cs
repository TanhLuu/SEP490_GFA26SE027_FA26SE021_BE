using BizConnect.IAM.Application.Features.Authorization.Commands.CreateRole;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Commands.CreateRole;

public sealed class CreateRoleCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    private Task<RoleView> Create(string name, string? code = null) =>
        new CreateRoleCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(new CreateRoleRequest { Code = code ?? "", Name = name, OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = _w.Tenant }), default);

    [Fact]
    public async Task CreatesRoleWithGeneratedCode()
    {
        var role = await Create("Thư ký sự kiện");

        Assert.Equal("THU_KY_SU_KIEN", role.Code);
        Assert.Equal("CUSTOM", role.RoleType);
    }

    [Fact]
    public Task CodeIsUnique() => Expect.Failure(() => Create("Biên tập", "CONTENT_EDITOR"), "ROLE_CODE_ALREADY_EXISTS");

    [Fact]
    public Task SystemCodesAreReserved() => Expect.Failure(() => Create("x", "SUPER_ADMIN"), "RESERVED_ROLE_CODE");
}
