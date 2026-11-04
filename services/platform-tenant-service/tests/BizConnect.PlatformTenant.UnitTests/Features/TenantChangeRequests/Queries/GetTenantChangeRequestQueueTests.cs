using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequestQueue;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries;

// FN-014-04 Review or request more information (SA)
public sealed class GetTenantChangeRequestQueueTests
{
    private readonly FakeChangeRequests _store = new();
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };
    private TenantAccessPolicy Access() => new(_actor);
    public GetTenantChangeRequestQueueTests() { _actor.Granted.Add(TenantPermissions.ProfileUpdate); _actor.Granted.Add(TenantPermissions.ProfileRead); }

    [Fact, UnitCase("FN-014-04", "UTCID05", "B", Pre = "Valid stored state", Input = "Noncanonical status",
        Return = "No queue response", Exception = "ApplicationValidationException")]
    public async Task FN014_04_UTCID05_RejectsUnknownStatus()
    {
        _actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => new GetTenantChangeRequestQueueQueryHandler(_store, Access(), _actor).Handle(new(null, "submitted"), default));
    }
}
