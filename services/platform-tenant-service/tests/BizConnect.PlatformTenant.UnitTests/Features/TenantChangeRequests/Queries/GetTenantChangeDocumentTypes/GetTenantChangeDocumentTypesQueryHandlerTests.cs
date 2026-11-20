using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeDocumentTypes;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries.GetTenantChangeDocumentTypes;

public sealed class GetTenantChangeDocumentTypesQueryHandlerTests
{
    private readonly FakeChangeRequests _store = new();
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };
    private readonly FakeDocumentCatalog _catalog = new();
    private TenantAccessPolicy Access() => new(_actor);
    public GetTenantChangeDocumentTypesQueryHandlerTests() { _actor.Granted.Add(TenantPermissions.ProfileUpdate); _actor.Granted.Add(TenantPermissions.ProfileRead); }

    [Fact]
    public async Task ReturnsAcceptedDocumentTypes()
    {
        var result = await new GetTenantChangeDocumentTypesQueryHandler(_store, Access(), _actor, _catalog).Handle(new(TestData.TenantId), default);

        Assert.Equal(_catalog.Types, result);
        Assert.Equal(1, _catalog.Reads);
    }
}
