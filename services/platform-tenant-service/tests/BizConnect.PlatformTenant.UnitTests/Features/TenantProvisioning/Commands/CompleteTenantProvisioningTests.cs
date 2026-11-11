using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.CompleteTenantProvisioning;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantProvisioning.Commands;

// FN-012-03 Track and complete activation
public sealed class CompleteTenantProvisioningTests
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

    [Fact, UnitCase("FN-012-03", "UTCID10", "N", Pre = "Paid tenant PROVISIONING; legal dossier approved; AA prepared", Input = "Complete provisioning, then repeat",
        Return = "Tenant and term ACTIVE; storage ensured; AA access event queued once; repeat reports WasAlreadyActive", Exception = "None")]
    public async Task FN012_03_UTCID10_ActivatesPreparedTenantAndReplaysWithoutSecondEvent()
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
}
