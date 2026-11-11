using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.GetTenantChangeRequestQueue;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries;

// FN-014-04 Review or request additional information
public sealed class GetTenantChangeRequestQueueTests
{
    private readonly FakeChangeRequests _store = new();
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };
    private TenantAccessPolicy Access() => new(_actor);
    public GetTenantChangeRequestQueueTests() { _actor.Granted.Add(TenantPermissions.ProfileUpdate); _actor.Granted.Add(TenantPermissions.ProfileRead); }

    [Fact, UnitCase("FN-014-04", "UTCID12", "B", Pre = "Queue status must be an exact status code", Input = "SA lists the queue with status 'submitted'",
        Return = "No queue returned", Exception = "ApplicationValidationException")]
    public async Task FN014_04_UTCID12_RejectsUnknownStatus()
    {
        _actor.IsSuperAdmin = true;

        await Assert.ThrowsAsync<ApplicationValidationException>(() => new GetTenantChangeRequestQueueQueryHandler(_store, Access(), _actor).Handle(new(null, "submitted"), default));
    }
}
