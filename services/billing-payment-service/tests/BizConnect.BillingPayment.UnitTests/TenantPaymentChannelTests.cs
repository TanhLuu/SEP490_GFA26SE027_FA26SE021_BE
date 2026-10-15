using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class TenantPaymentChannelTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private static BillingConfigurationService Service(Store store, string role = "ASSOCIATION_ADMIN", Guid? scope = null)
    {
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(),role,"SYSTEM",role == "SUPER_ADMIN" ? "PLATFORM" : role == "BUSINESS_OWNER" ? "COMPANY" : "TENANT",scope ?? Tenant));
        return new(store,actor,TimeProvider.System);
    }

    [Fact]
    public async Task AssociationChoosesItsOwnChannelIndependentlyOfThePlatformChannel()
    {
        var store = new Store(); var service = Service(store);
        var channels = await service.AvailableChannelsAsync(Tenant,default);
        Assert.Equal(2,channels.Count);
        var configuration = await service.CreateConfigurationAsync(new() {
            TenantId = Tenant, PaymentChannelId = store.Channels[1].PaymentChannelId,
            DestinationType = DestinationType.MERCHANT_ACCOUNT, DestinationReference = "association-client",
            SecretReference = "secret://association/payos", VerificationMethod = VerificationMethod.WEBHOOK
        },default);
        await service.ConfigurationStatusAsync(Tenant,configuration.TenantPaymentConfigurationId,true,default);
        var selected = await service.DefaultAsync(Tenant,configuration.TenantPaymentConfigurationId,default);
        Assert.True(selected.IsDefault);
        Assert.Equal(store.Channels[1].PaymentChannelId,selected.PaymentChannelId);
        Assert.Equal(ActiveStatus.ACTIVE,store.Channels[0].Status);
        Assert.Equal(ActiveStatus.INACTIVE,store.Channels[1].Status);
    }

    [Fact]
    public async Task SwitchingChannelsClearsOnlyThisTenantsPreviousChoice()
    {
        var store = new Store();
        var previous = store.Add(Tenant,0,true);
        var payos = store.Add(Tenant,1,false);
        var foreign = store.Add(Guid.NewGuid(),0,true);
        await Service(store).DefaultAsync(Tenant,payos.TenantPaymentConfigurationId,default);
        Assert.False(previous.IsDefault);
        Assert.True(payos.IsDefault);
        Assert.True(foreign.IsDefault);
        Assert.Equal(ActiveStatus.ACTIVE,previous.Status);
        Assert.Equal("merchant-0",previous.DestinationReference);
        Assert.Equal(Tenant,store.LockedTenant);
        Assert.Equal(2,store.Saves);
    }

    [Theory]
    [InlineData("SUPER_ADMIN")]
    [InlineData("BUSINESS_OWNER")]
    [InlineData("CUSTOM")]
    public async Task OtherRolesCannotSelectForAnAssociation(string role)
    {
        var store = new Store(); var service = Service(store,role);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.AvailableChannelsAsync(Tenant,default));
        Assert.Equal(403,error.Status); Assert.Equal(0,store.Saves);
    }

    [Fact]
    public async Task ForeignTenantIsDeniedBeforeAnyMutation()
    {
        var store = new Store(); var foreign = store.Add(Guid.NewGuid(),1,false);
        var error = await Assert.ThrowsAsync<BillingException>(() => Service(store).DefaultAsync(foreign.TenantId,foreign.TenantPaymentConfigurationId,default));
        Assert.Equal(403,error.Status); Assert.Equal(0,store.Saves); Assert.False(foreign.IsDefault);
    }

    private sealed class Store : IBillingConfigurationStore
    {
        public List<PaymentChannel> Channels { get; } = [
            new() { PaymentChannelId = Guid.NewGuid(), Code = "PAYOS", ProviderCode = PaymentProvider.PAYOS, ChannelType = PaymentChannelType.ONLINE_GATEWAY, Status = ActiveStatus.ACTIVE },
            new() { PaymentChannelId = Guid.NewGuid(), Code = "PAYOS", ProviderCode = PaymentProvider.PAYOS, ChannelType = PaymentChannelType.ONLINE_GATEWAY, Status = ActiveStatus.INACTIVE }
        ];
        public List<TenantPaymentConfiguration> Configurations { get; } = [];
        public Guid? LockedTenant { get; private set; }
        public int Saves { get; private set; }
        public TenantPaymentConfiguration Add(Guid tenant,int channel,bool selected)
        {
            var c = new TenantPaymentConfiguration { TenantPaymentConfigurationId = Guid.NewGuid(), TenantId = tenant,
                PaymentChannelId = Channels[channel].PaymentChannelId, DestinationType = DestinationType.MERCHANT_ACCOUNT,
                DestinationReference = "merchant-" + channel, SecretReference = "secret://tests/merchant", IsDefault = selected, Status = ActiveStatus.ACTIVE };
            Configurations.Add(c); return c;
        }
        public Task<T> InTenantTransactionAsync<T>(Guid tenantId,Func<Task<T>> operation,CancellationToken ct) { LockedTenant = tenantId; return operation(); }
        public Task<IReadOnlyList<PaymentChannel>> ChannelsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PaymentChannel>>(Channels);
        public Task<PaymentChannel?> ChannelByIdAsync(Guid id,CancellationToken ct) => Task.FromResult(Channels.SingleOrDefault(c => c.PaymentChannelId == id));
        public Task<PaymentChannel?> CanonicalChannelAsync(CancellationToken ct) => throw new InvalidOperationException("Tenant configuration must not use the platform selection.");
        public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id,Guid tenantId,CancellationToken ct) => Task.FromResult(Configurations.SingleOrDefault(c => c.TenantPaymentConfigurationId == id && c.TenantId == tenantId));
        public Task<IReadOnlyList<TenantPaymentConfiguration>> DefaultsAsync(Guid tenantId,CancellationToken ct) => Task.FromResult<IReadOnlyList<TenantPaymentConfiguration>>(Configurations.Where(c => c.TenantId == tenantId && c.Status == ActiveStatus.ACTIVE && c.IsDefault).ToArray());
        public void AddConfiguration(TenantPaymentConfiguration c) => Configurations.Add(c);
        public Task SaveAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
        public Task<ChargeRule?> RuleAsync(Guid id,Guid tenantId,CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<ChargeRule>> RuleFamilyAsync(Guid tenantId,ChargeType type,Guid source,CancellationToken ct) => throw new NotImplementedException();
        public Task<Page<ChargeRule>> RulesAsync(Guid tenantId,ChargeType? type,Guid? source,ActiveStatus? status,DateTimeOffset? effectiveAt,int page,int size,CancellationToken ct) => throw new NotImplementedException();
        public Task<Page<TenantPaymentConfiguration>> ConfigurationsAsync(Guid tenantId,ActiveStatus? status,int page,int size,CancellationToken ct) => throw new NotImplementedException();
        public void AddRule(ChargeRule rule) => throw new NotImplementedException();
    }
}
