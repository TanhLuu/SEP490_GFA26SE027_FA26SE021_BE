using BizConnect.IAM.Application.Features.Authorization.Queries.ListRoles;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authorization.Queries.ListRoles;

public sealed class ListRolesQueryHandlerTests
{
    private readonly AssociationWorld _w = new();
    private IamHarness H => _w.H;

    [Fact]
    public Task NeedsReadPermission() => Expect.Failure(
        () => new ListRolesQueryHandler(H.Rbac, _w.Roles(new FakeCurrent(H.Accounts.Seed("owner@abc.vn").AccountId, Guid.NewGuid())))
            .Handle(new(OwnerScopeType.PLATFORM, null, 1, 20), default),
        "FORBIDDEN");
}
