using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantStorage.Queries.GetTenantStorageStatus;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantStorage.Queries;

// FN-013-01 Look up associations and operating status
public sealed class GetTenantStorageStatusTests
{
    private readonly FakeStorageProvisioner _storage = new();

    [Fact, UnitCase("FN-013-01", "UTCID01", "N", Pre = "Tenant storage already prepared", Input = "Tenant id",
        Return = "Stored service states; no provisioning", Exception = "None")]
    public async Task FN013_01_UTCID01_ReadsWithoutProvisioning()
    {
        var result = await new GetTenantStorageStatusQueryHandler(_storage).Handle(new(TestData.TenantId), default);

        Assert.True(result.Ready);
        Assert.Equal(_storage.Result, result.Services);
        Assert.Empty(_storage.Ensured);
        Assert.Equal(TestData.TenantId, Assert.Single(_storage.Inspected));
    }
}
