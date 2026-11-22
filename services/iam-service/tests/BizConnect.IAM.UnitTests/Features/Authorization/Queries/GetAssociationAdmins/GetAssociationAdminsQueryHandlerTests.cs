using BizConnect.IAM.Application.Features.Authorization.Queries.GetAssociationAdmins;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.GetAssociationAdmins;

public sealed class GetAssociationAdminsQueryHandlerTests
{
    [Fact]
    public async Task ReturnsCurrentAdministratorsOfTenant()
    {
        var holders = new FakeRoleHolders();
        var tenant = Guid.NewGuid();
        var admin = Guid.NewGuid();
        holders.Holders[("ASSOCIATION_ADMIN", tenant)] = [admin];

        var result = await new GetAssociationAdminsQueryHandler(holders, new FixedClock()).Handle(new(tenant), default);

        Assert.Equal([admin], result);
        Assert.Equal(("ASSOCIATION_ADMIN", ScopeType.TENANT, tenant), (holders.Asked!.Value.Role, holders.Asked.Value.Scope, holders.Asked.Value.Id!.Value));
    }

    [Fact]
    public async Task TenantWithoutAdministratorReturnsNone()
    {
        var result = await new GetAssociationAdminsQueryHandler(new FakeRoleHolders(), new FixedClock()).Handle(new(Guid.NewGuid()), default);

        Assert.Empty(result);
    }
}
