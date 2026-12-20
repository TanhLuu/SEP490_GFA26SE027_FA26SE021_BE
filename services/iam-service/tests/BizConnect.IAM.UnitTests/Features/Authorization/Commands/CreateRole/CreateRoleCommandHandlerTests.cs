using BizConnect.IAM.Application.Features.Authorization.Commands.CreateRole;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Commands.CreateRole;

/// <summary>
/// Validate names within the association and reject reserved codes or non-delegable permissions before
/// creating the role.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateRoleCommandHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    private Task<RoleView> Create(string name, string? code = null, Guid? tenant = null, params string[] permissions) =>
        new CreateRoleCommandHandler(H.Rbac, _w.Roles(), H.Clock).Handle(new(new CreateRoleRequest { Code = code ?? "", Name = name,
            OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = tenant ?? _w.Tenant, PermissionCodes = permissions.Length > 0 ? [.. permissions] : null }), default);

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
    public async Task NameIsUniqueInTheAssociationIgnoringCaseAndSpaces()
    {
        await Expect.Failure(() => Create("BIEN TAP   noi dung"), "ROLE_NAME_ALREADY_EXISTS");

        Assert.Single(H.Rbac.Roles.Values, r => r.RoleType == RoleType.CUSTOM);
    }

    [Fact]
    public async Task AnotherAssociationMayReuseTheName()
    {
        var other = Guid.NewGuid();
        H.Authorization.Allow("iam.roles.manage", new Scope(ScopeType.TENANT, other));

        var role = await Create("Bien tap noi dung", tenant: other);

        Assert.Equal("Bien tap noi dung", role.Name);
    }

    [Fact]
    public async Task CreatesRoleWithItsPermissionsInOneStep()
    {
        var role = await Create("Nhân sự  sự kiện", permissions: "COMMUNITY_EVENT_MANAGE");

        Assert.Equal(("Nhân sự sự kiện", 1L), (role.Name, role.Version));
        Assert.Equal(["COMMUNITY_EVENT_MANAGE"], H.Rbac.RolePermissionCodes[role.RoleId]);
    }

    [Fact]
    public async Task UndelegablePermissionLeavesNoRoleBehind()
    {
        await Expect.Failure(() => Create("Nhân sự khảo sát", permissions: "COMMUNITY_SURVEY_MANAGE"), "FORBIDDEN");

        Assert.DoesNotContain(H.Rbac.Roles.Values, r => r.Name == "Nhân sự khảo sát");
    }

    [Fact]
    public Task SystemCodesAreReserved() => Expect.Failure(() => Create("x", "SUPER_ADMIN"), "RESERVED_ROLE_CODE");
}
