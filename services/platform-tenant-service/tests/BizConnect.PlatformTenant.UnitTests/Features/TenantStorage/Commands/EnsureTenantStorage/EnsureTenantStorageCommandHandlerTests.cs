using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantStorage.Commands.EnsureTenantStorage;
using BizConnect.PlatformTenant.Application.Features.TenantStorage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantStorage.Commands.EnsureTenantStorage;

/// <summary>
/// Do not provision storage before the initial payment has been verified.
/// </summary>
[Trait("Scope", "Core")]
public sealed class EnsureTenantStorageCommandHandlerTests
{
    private readonly FakeStorageProvisioner _storage = new();
    private readonly FakeActivation _tenants = new();

    private Task<TenantStorageResponse> Ensure(EnsureTenantStorageCommand request, CancellationToken ct = default) =>
        new EnsureTenantStorageCommandHandler(_storage, _tenants).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task EnsuresAndReportsStorage()
    {
        _tenants.Row.StartProvisioning(TestData.Now);
        _tenants.Row.Subscriptions[0].ConfirmVerifiedPayment(Guid.NewGuid(), TestData.Now);
        var result = await Ensure(new(TestData.TenantId));

        Assert.True(result.Ready);
        Assert.Equal(TestData.TenantId, Assert.Single(_storage.Ensured));
        Assert.Equal(_storage.Result, result.Services);
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData(TenantStatus.PENDING)]
    [InlineData(TenantStatus.PROVISIONING)]
    public async Task UnverifiedInitialPayment_DoesNotCallStorage(TenantStatus status)
    {
        _tenants.Row.Status = status;
        await Assert.ThrowsAsync<ConflictException>(() => Ensure(new(TestData.TenantId)));
        Assert.Empty(_storage.Ensured);
        Assert.Empty(_storage.Inspected);
    }
}
