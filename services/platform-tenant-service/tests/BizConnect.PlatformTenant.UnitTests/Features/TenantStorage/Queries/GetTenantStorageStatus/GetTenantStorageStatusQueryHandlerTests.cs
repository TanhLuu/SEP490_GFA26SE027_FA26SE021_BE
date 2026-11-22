using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantStorage.Queries.GetTenantStorageStatus;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantStorage.Queries.GetTenantStorageStatus;

public sealed class GetTenantStorageStatusQueryHandlerTests
{
    private readonly FakeStorageProvisioner _storage = new();

    [Fact]
    public async Task ReadsWithoutProvisioning()
    {
        var result = await new GetTenantStorageStatusQueryHandler(_storage).Handle(new(TestData.TenantId), default);

        Assert.True(result.Ready);
        Assert.Equal(_storage.Result, result.Services);
        Assert.Empty(_storage.Ensured);
        Assert.Equal(TestData.TenantId, Assert.Single(_storage.Inspected));
    }
}
