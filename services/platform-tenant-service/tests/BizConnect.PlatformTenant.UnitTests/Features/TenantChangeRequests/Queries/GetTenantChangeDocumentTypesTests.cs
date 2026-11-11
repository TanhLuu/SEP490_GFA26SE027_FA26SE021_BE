using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeDocumentTypes;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries;

// FN-014-02 Create, edit and submit a change request
public sealed class GetTenantChangeDocumentTypesTests
{
    private readonly FakeChangeRequests _store = new();
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };
    private readonly FakeDocumentCatalog _catalog = new();
    private TenantAccessPolicy Access() => new(_actor);
    public GetTenantChangeDocumentTypesTests() { _actor.Granted.Add(TenantPermissions.ProfileUpdate); _actor.Granted.Add(TenantPermissions.ProfileRead); }

    [Fact, UnitCase("FN-014-02", "UTCID07", "N", Pre = "Association administrator", Input = "List document types for change requests",
        Return = "Accepted types from the catalog", Exception = "None")]
    public async Task FN014_02_UTCID07_ReturnsAcceptedDocumentTypes()
    {
        var result = await new GetTenantChangeDocumentTypesQueryHandler(_store, Access(), _actor, _catalog).Handle(new(TestData.TenantId), default);

        Assert.Equal(_catalog.Types, result);
        Assert.Equal(1, _catalog.Reads);
    }
}
