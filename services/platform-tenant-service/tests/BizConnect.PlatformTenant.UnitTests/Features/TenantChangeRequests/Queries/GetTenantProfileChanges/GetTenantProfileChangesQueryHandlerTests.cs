using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantProfileChanges;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries.GetTenantProfileChanges;

public sealed class GetTenantProfileChangesQueryHandlerTests
{
    private readonly FakeChangeRequests _store = new();
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };
    private TenantAccessPolicy Access() => new(_actor);
    public GetTenantProfileChangesQueryHandlerTests() { _actor.Granted.Add(TenantPermissions.ProfileUpdate); _actor.Granted.Add(TenantPermissions.ProfileRead); }

    [Fact]
    public async Task ReturnsScopedHistory()
    {
        var row = _store.Seed(TenantChangeRequestStatus.SUBMITTED);
        _store.Changes.Add(new() { ChangeId = Guid.NewGuid(), TenantId = TestData.TenantId, Field = "DISPLAY_NAME", NewValue = "Approved name", ChangedAt = TestData.Now });

        var result = await new GetTenantProfileChangesQueryHandler(_store, Access(), _actor).Handle(new(TestData.TenantId, false), default);

        Assert.Equal("DISPLAY_NAME", Assert.Single(result).Field);
        Assert.Equal(0, _store.Saves);
    }
}
