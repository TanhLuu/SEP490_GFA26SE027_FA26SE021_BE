using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class PaymentChannelAdministrationTests
{
    [Fact]
    public async Task CheckoutMetadataFollowsTheActiveChannelWithoutExposingMerchantFields()
    {
        var store = new Store(); var reader = new PlatformPaymentChannelReader(store);
        store.Rows[0].Status = ActiveStatus.INACTIVE;
        store.Rows[1].Status = ActiveStatus.ACTIVE; store.Rows[1].DisplayName = "PayOS";
        var view = await reader.Handle(new GetPlatformPaymentChannelQuery(), default);
        Assert.True(view.Available); Assert.Equal("PAYOS", view.ProviderCode); Assert.Equal("PayOS", view.DisplayName);
        var fields = typeof(PlatformPaymentChannelView).GetProperties().Select(p => p.Name).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { "Available", "DisplayName", "ProviderCode" }, fields);
        Assert.Equal(0, store.Saves);
    }
    [Fact]
    public async Task CheckoutMetadataDoesNotAdvertiseAnInactiveFallback()
    {
        var store = new Store(); store.Rows.ForEach(c => c.Status = ActiveStatus.INACTIVE);
        var view = await new PlatformPaymentChannelReader(store).Handle(new GetPlatformPaymentChannelQuery(), default);
        Assert.False(view.Available); Assert.Null(view.ProviderCode); Assert.Null(view.DisplayName);
    }
    [Fact]
    public async Task CheckoutMetadataRejectsAmbiguousSelection()
    {
        var store = new Store(); store.Rows.ForEach(c => c.Status = ActiveStatus.ACTIVE);
        Assert.Equal("PAYMENT_CHANNEL_SELECTION_AMBIGUOUS", (await Assert.ThrowsAsync<BillingException>(() =>
            new PlatformPaymentChannelReader(store).Handle(new GetPlatformPaymentChannelQuery(), default))).Code);
    }
    [Fact]
    public async Task SwitchingAndStoppingOnlyChangeChannelAvailability()
    {
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));
        var store = new Store();
        var service = new PaymentChannelAdministration(actor, store);
        await service.Handle(new SetPaymentChannelCommand(store.Rows[1].PaymentChannelId, true), default);
        Assert.Equal(ActiveStatus.INACTIVE, store.Rows[0].Status);
        Assert.Equal(ActiveStatus.ACTIVE, store.Rows[1].Status);
        await service.Handle(new SetPaymentChannelCommand(store.Rows[1].PaymentChannelId, false), default);
        Assert.All(store.Rows, c => Assert.Equal(ActiveStatus.INACTIVE, c.Status));
        Assert.Equal(2, store.Saves);
        Assert.Equal(2, store.Transactions);
    }

    [Theory]
    [InlineData("ASSOCIATION_ADMIN", "SYSTEM", "TENANT")]
    [InlineData("BUSINESS_OWNER", "SYSTEM", "COMPANY")]
    [InlineData("SUPER_ADMIN", "CUSTOM", "PLATFORM")]
    public async Task NonPlatformSuperAdminCannotListOrSwitch(string role, string kind, string scope)
    {
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, kind, scope, scope == "PLATFORM" ? null : Guid.NewGuid()));
        var store = new Store();
        var service = new PaymentChannelAdministration(actor, store);
        Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.Handle(new ListPaymentChannelsQuery(), default))).Status);
        Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.Handle(new SetPaymentChannelCommand(store.Rows[1].PaymentChannelId, true), default))).Status);
        Assert.Equal(0, store.Saves);
    }
    [Fact]
    public async Task MissingMerchantCannotActivateOrReplaceTheCurrentPlatformChannel()
    {
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));
        var store = new Store(); var service = new PaymentChannelAdministration(actor, store, new NotReady());
        Assert.Equal("MERCHANT_CREDENTIAL_NOT_AVAILABLE", (await Assert.ThrowsAsync<BillingException>(() =>
            service.Handle(new SetPaymentChannelCommand(store.Rows[1].PaymentChannelId, true), default))).Code);
        Assert.Equal(ActiveStatus.ACTIVE, store.Rows[0].Status); Assert.Equal(ActiveStatus.INACTIVE, store.Rows[1].Status);
        Assert.Equal(0, store.Saves);
    }
    private sealed class NotReady : IMerchantReadiness
    {
        public Task PlatformAsync(PaymentProvider provider, CancellationToken ct) => throw new BillingException(422, "MERCHANT_CREDENTIAL_NOT_AVAILABLE");
        public Task TenantAsync(TenantPaymentConfiguration configuration, PaymentProvider provider, CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class Store : IPaymentChannelAdministrationStore
    {
        public List<PaymentChannel> Rows { get; } = [
            new() { PaymentChannelId = Guid.NewGuid(), Code = "PAYOS", ProviderCode = PaymentProvider.PAYOS, ChannelType = PaymentChannelType.ONLINE_GATEWAY, Status = ActiveStatus.ACTIVE },
            new() { PaymentChannelId = Guid.NewGuid(), Code = "PAYOS", ProviderCode = PaymentProvider.PAYOS, ChannelType = PaymentChannelType.ONLINE_GATEWAY, Status = ActiveStatus.INACTIVE }];
        public int Saves { get; private set; }
        public int Transactions { get; private set; }
        public Task<IReadOnlyList<PaymentChannel>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PaymentChannel>>(Rows);
        public Task<T> InGlobalTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) { Transactions++; return action(); }
        public Task SaveAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
    }
}
