using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.CompleteTenantProvisioning;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantProvisioning.Commands.CompleteTenantProvisioning;

public sealed class CompleteTenantProvisioningCommandHandlerTests
{
    private readonly FakeActivation _store = new();
    private readonly FakeStorageProvisioner _storage = new();
    private readonly TestClock _clock = new();
    private TenantProvisioningActions Actions() => new(_store,_store,_storage,_clock);
    private void Prepare()
    {
        _store.Row.StartProvisioning(TestData.Now.AddDays(-1));
        _store.Row.Subscriptions[0].ConfirmVerifiedPayment(Guid.NewGuid(),TestData.Now.AddDays(-1));
    }

    private Task<TenantActivationResult> Complete() =>
        new CompleteTenantProvisioningCommandHandler(Actions()).Handle(new(TestData.TenantId), default);

    [Fact]
    public async Task ActivatesPreparedTenantAndReplaysWithoutSecondEvent()
    {
        Prepare();

        var result = await Complete();

        Assert.Equal(("ACTIVE", "ACTIVE", false), (result.TenantStatus, result.SubscriptionStatus, result.WasAlreadyActive));
        Assert.Equal(TestData.TenantId, Assert.Single(_storage.Ensured));
        Assert.Equal(IntegrationEventTypes.AssociationAdminAccessActivationRequested, Assert.Single(_store.Added.OfType<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
        Assert.True((await Complete()).WasAlreadyActive);
        Assert.Single(_store.Added.OfType<OutboxMessage>());
        Assert.Equal(1, _store.Saves);
    }

    [Theory]
    [InlineData(TenantStatus.PENDING)]
    [InlineData(TenantStatus.PROVISIONING)]
    [InlineData(TenantStatus.ACTIVE)]
    public async Task UnverifiedInitialPayment_CannotCreateStorageOrActivate(TenantStatus status)
    {
        _store.Row.Status = status;
        await Assert.ThrowsAsync<ConflictException>(Complete);
        Assert.Empty(_storage.Ensured);
        Assert.Empty(_store.Added);
        Assert.Equal(status, _store.Row.Status);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, _store.Row.Subscriptions[0].Status);
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task MissingTenant_DoesNotCreateStorage()
    {
        _store.Row.TenantId = Guid.NewGuid();
        await Assert.ThrowsAsync<NotFoundException>(Complete);
        Assert.Empty(_storage.Ensured);
    }

    [Fact]
    public async Task StorageFailure_DoesNotActivateOrGrantAdministratorAccess()
    {
        Prepare();
        _storage.Failure = new HttpRequestException("Storage unavailable");
        await Assert.ThrowsAsync<HttpRequestException>(Complete);
        Assert.Equal(TenantStatus.PROVISIONING, _store.Row.Status);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, _store.Row.Subscriptions[0].Status);
        Assert.Empty(_store.Added);
        Assert.Equal(0, _store.Saves);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task IncompleteLegalOrIamPreparation_CannotActivate(bool legalApproved, bool preparationComplete)
    {
        Prepare();
        _store.LegalApproved = legalApproved;
        _store.PreparationComplete = preparationComplete;
        await Assert.ThrowsAsync<ConflictException>(Complete);
        Assert.Equal(TenantStatus.PROVISIONING, _store.Row.Status);
        Assert.Empty(_store.Added);
        Assert.Equal(0, _store.Saves);
    }
}
