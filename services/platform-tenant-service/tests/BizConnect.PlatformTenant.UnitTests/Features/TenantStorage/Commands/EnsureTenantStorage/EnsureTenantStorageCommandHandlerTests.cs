using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantStorage.Commands.EnsureTenantStorage;
using BizConnect.PlatformTenant.Application.Features.TenantStorage;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantStorage.Commands.EnsureTenantStorage;

public sealed class EnsureTenantStorageCommandHandlerTests
{
    private readonly FakeStorageProvisioner _storage = new();

    private Task<TenantStorageResponse> Ensure(EnsureTenantStorageCommand request, CancellationToken ct = default) =>
        new EnsureTenantStorageCommandHandler(_storage).Handle(request, ct);

    [Fact]
    public async Task EnsuresAndReportsStorage()
    {
        var result = await Ensure(new(TestData.TenantId));

        Assert.True(result.Ready);
        Assert.Equal(TestData.TenantId, Assert.Single(_storage.Ensured));
        Assert.Equal(_storage.Result, result.Services);
    }
}
