using BizConnect.IAM.Application.Features.Authorization.Queries.GetEffectivePermissions;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.GetEffectivePermissions;

public sealed class GetEffectivePermissionsQueryHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    [Fact]
    public async Task ShowsOwnEffectivePermissions()
    {
        var effective = await new GetEffectivePermissionsQueryHandler(H.Authorization, _w.Admin, _w.Roles()).Handle(new(ScopeType.TENANT, _w.Tenant), default);

        Assert.Contains("COMMUNITY_CONTENT_MANAGE", effective.Permissions);
    }
}
