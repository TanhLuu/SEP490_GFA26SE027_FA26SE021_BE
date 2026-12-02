using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantStorage.Commands.EnsureTenantStorage;
using BizConnect.PlatformTenant.Application.Features.TenantStorage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantStorage.Commands.EnsureTenantStorage;

public sealed class EnsureTenantStorageCommandHandlerTests
{
    private readonly FakeStorageProvisioner _storage = new();
    private readonly FakeActivation _tenants = new();

    private Task<TenantStorageResponse> Ensure(EnsureTenantStorageCommand request, CancellationToken ct = default) =>
        new EnsureTenantStorageCommandHandler(_storage, _tenants).Handle(request, ct);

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

    [Theory]
    [InlineData(TenantStatus.PENDING)]
    [InlineData(TenantStatus.PROVISIONING)]
    [InlineData(TenantStatus.ACTIVE)]
    [InlineData(TenantStatus.SUSPENDED)]
    public async Task UnverifiedInitialPayment_DoesNotCallStorage(TenantStatus status)
    {
        _tenants.Row.Status = status;
        await Assert.ThrowsAsync<ConflictException>(() => Ensure(new(TestData.TenantId)));
        Assert.Empty(_storage.Ensured);
        Assert.Empty(_storage.Inspected);
    }

    [Theory]
    [InlineData(TenantStatus.CLOSING)]
    [InlineData(TenantStatus.CLOSED)]
    public async Task ClosedTenant_DoesNotCallStorageEvenWithPaidInitialTerm(TenantStatus status)
    {
        _tenants.Row.Status = status;
        _tenants.Row.Subscriptions[0].ConfirmVerifiedPayment(Guid.NewGuid(), TestData.Now);
        await Assert.ThrowsAsync<ConflictException>(() => Ensure(new(TestData.TenantId)));
        Assert.Empty(_storage.Ensured);
    }

    [Theory]
    [InlineData(TenantStatus.ACTIVE, TenantSubscriptionStatus.CANCELLED)]
    [InlineData(TenantStatus.ACTIVE, TenantSubscriptionStatus.EXPIRED)]
    [InlineData(TenantStatus.SUSPENDED, TenantSubscriptionStatus.EXPIRED)]
    public async Task PreviouslyPaidInitialTerm_AllowsStorageRepair(TenantStatus status, TenantSubscriptionStatus termStatus)
    {
        _tenants.Row.Status = status;
        var term = _tenants.Row.Subscriptions[0];
        term.ConfirmVerifiedPayment(Guid.NewGuid(), TestData.Now);
        term.Status = termStatus;

        Assert.True((await Ensure(new(TestData.TenantId))).Ready);
        Assert.Single(_storage.Ensured);
        Assert.Equal(status, _tenants.Row.Status);
        Assert.Equal(0, _tenants.Saves);
    }

    [Fact]
    public async Task MissingTenant_DoesNotCallStorage()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Ensure(new(Guid.NewGuid())));
        Assert.Empty(_storage.Ensured);
    }

    [Fact]
    public async Task PendingTenant_CannotUsePaidInitialTermToSkipPaymentProcessing()
    {
        _tenants.Row.Subscriptions[0].ConfirmVerifiedPayment(Guid.NewGuid(), TestData.Now);
        await Assert.ThrowsAsync<ConflictException>(() => Ensure(new(TestData.TenantId)));
        Assert.Empty(_storage.Ensured);
    }

    [Fact]
    public async Task PaidRenewal_CannotSubstituteForUnverifiedInitialPayment()
    {
        _tenants.Row.Status = TenantStatus.PROVISIONING;
        TestData.Term(_tenants.Row).Operation = SubscriptionOperation.RENEW;
        await Assert.ThrowsAsync<ConflictException>(() => Ensure(new(TestData.TenantId)));
        Assert.Empty(_storage.Ensured);
    }
}
