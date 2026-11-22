using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.RecoverProvisioning;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantProvisioning.Commands.RecoverProvisioning;

public sealed class RecoverProvisioningCommandHandlerTests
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
    private readonly FakeIntegrationTransport _transport = new();

    private Task Recover() =>
        new RecoverProvisioningCommandHandler(_store, new IntegrationEventsActions(_transport), Actions()).Handle(new(), default);

    [Fact]
    public async Task DispatchesInvoicesAndCompletesReadyTenant()
    {
        Prepare();

        await Recover();

        Assert.Equal((1, 1, TenantStatus.ACTIVE), (_transport.Dispatches, _store.Clears, _store.Row.Status));
        Assert.Single(_store.Added.OfType<OutboxMessage>());
    }
}
