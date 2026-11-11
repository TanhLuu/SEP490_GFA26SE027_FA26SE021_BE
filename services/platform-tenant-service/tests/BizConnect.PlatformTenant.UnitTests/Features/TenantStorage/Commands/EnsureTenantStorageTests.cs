using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantStorage.Commands.EnsureTenantStorage;
using BizConnect.PlatformTenant.Application.Features.TenantStorage;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantStorage.Commands;

// FN-012-03 Track and complete activation
public sealed class EnsureTenantStorageTests
{
    private readonly FakeStorageProvisioner _storage = new();

    private Task<TenantStorageResponse> Ensure(EnsureTenantStorageCommand request, CancellationToken ct = default) =>
        new EnsureTenantStorageCommandHandler(_storage).Handle(request, ct);

    [Fact, UnitCase("FN-012-03", "UTCID13", "N", Pre = "Tenant being provisioned", Input = "Tenant id",
        Return = "Provisioning called once; READY states returned", Exception = "None")]
    public async Task FN012_03_UTCID13_EnsuresAndReportsStorage()
    {
        var result = await Ensure(new(TestData.TenantId));

        Assert.True(result.Ready);
        Assert.Equal(TestData.TenantId, Assert.Single(_storage.Ensured));
        Assert.Equal(_storage.Result, result.Services);
    }
}
