using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantProfileChanges;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries;

// FN-014-01 Update permitted information and branding
public sealed class GetTenantProfileChangesTests
{
    private readonly FakeChangeRequests _store = new();
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };
    private TenantAccessPolicy Access() => new(_actor);
    public GetTenantProfileChangesTests() { _actor.Granted.Add(TenantPermissions.ProfileUpdate); _actor.Granted.Add(TenantPermissions.ProfileRead); }

    [Fact, UnitCase("FN-014-01", "UTCID01", "N", Pre = "Approved DISPLAY_NAME change recorded", Input = "AA views profile change history",
        Return = "DISPLAY_NAME change returned; nothing saved", Exception = "None")]
    public async Task FN014_01_UTCID01_ReturnsScopedHistory()
    {
        var row = _store.Seed(TenantChangeRequestStatus.SUBMITTED);
        _store.Changes.Add(new() { ChangeId = Guid.NewGuid(), TenantId = TestData.TenantId, Field = "DISPLAY_NAME", NewValue = "Approved name", ChangedAt = TestData.Now });

        var result = await new GetTenantProfileChangesQueryHandler(_store, Access(), _actor).Handle(new(TestData.TenantId, false), default);

        Assert.Equal("DISPLAY_NAME", Assert.Single(result).Field);
        Assert.Equal(0, _store.Saves);
    }
}
