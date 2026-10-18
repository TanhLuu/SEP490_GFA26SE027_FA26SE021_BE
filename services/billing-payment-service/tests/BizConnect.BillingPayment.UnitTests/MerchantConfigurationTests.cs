using System.Text;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Payments;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class MerchantConfigurationTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private static MerchantCipher Cipher() => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
        ["CredentialEncryption:CurrentKeyVersion"] = "unit-v1",
        ["CredentialEncryption:Keys:unit-v1"] = Convert.ToBase64String(Enumerable.Repeat((byte)31, 32).ToArray())
    }).Build());
    private static MerchantConfigurationService Service(Store store, string role = "SUPER_ADMIN", Guid? tenant = null)
    {
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, "SYSTEM",
            role == "SUPER_ADMIN" ? "PLATFORM" : role == "BUSINESS_OWNER" ? "COMPANY" : "TENANT", tenant));
        return new(actor, store, Cipher(), TimeProvider.System);
    }
    private static MerchantConfigurationInput Merchant(Guid? version = null) => new() {
        MerchantId = "merchant-a", ApiKey = "fixture-api", ChecksumKey = "fixture-checksum", ExpectedVersion = version
    };
    [Fact]
    public async Task PlatformSave_BlankKeepsKeys_RotationRetainsOriginalVersion_ResponsesContainNoSecrets()
    {
        var store = new Store(); var service = Service(store);
        var first = await service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant()), default);
        var original = store.Credentials.Single(); var bytes = original.CredentialCiphertext.ToArray();
        var second = await service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null,
            new() { MerchantId = "merchant-a", ExpectedVersion = first.Version }), default);
        var kept = Cipher().Unprotect(store.Credentials.Single(x => x.IsCurrent));
        Assert.Equal("fixture-api", kept.ApiKey); Assert.Equal("fixture-checksum", kept.ChecksumKey);
        await service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, new() {
            MerchantId = "merchant-a", ExpectedVersion = second.Version, ChecksumKey = "fixture-replacement"
        }), default);
        Assert.Equal("fixture-replacement", Cipher().Unprotect(store.Credentials.Single(x => x.IsCurrent)).ChecksumKey);
        Assert.Equal("fixture-checksum", Cipher().Unprotect(original).ChecksumKey);
        Assert.Equal(bytes, original.CredentialCiphertext); Assert.False(original.IsCurrent);
        var view = await service.Handle(new GetMerchantConfigurationQuery(store.PayOs, null), default);
        var response = JsonSerializer.Serialize(view);
        Assert.DoesNotContain("fixture-", response); Assert.DoesNotContain("Ciphertext", response);
        Assert.DoesNotContain("KeyVersion", response); Assert.DoesNotContain("SecretReference", response);
        Assert.DoesNotContain("fixture-checksum", Encoding.UTF8.GetString(original.CredentialCiphertext));
        Assert.Single(store.Credentials, x => x.IsCurrent);
    }
    [Fact]
    public async Task AssociationPayOs_UsesOwnMerchant_ChangesCreateInactiveConfigAndPreserveOldConfig()
    {
        var store = new Store(); var service = Service(store, "ASSOCIATION_ADMIN", Tenant);
        var first = await service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, Tenant, new() {
            MerchantId = "client-a", ApiKey = "fixture-api", ChecksumKey = "fixture-checksum"
        }), default);
        var config = Assert.Single(store.Configurations); Assert.Equal(Tenant, config.TenantId);
        Assert.Equal(ActiveStatus.INACTIVE, config.Status); Assert.False(config.IsDefault);
        config.Status = ActiveStatus.ACTIVE; config.IsDefault = true;
        var next = await service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, Tenant, new() {
            MerchantId = "client-b", ApiKey = "fixture-api-b", ChecksumKey = "fixture-checksum-b", ExpectedVersion = first.Version
        }), default);
        Assert.NotEqual(first.TenantPaymentConfigurationId, next.TenantPaymentConfigurationId);
        Assert.Equal(ActiveStatus.INACTIVE, next.TenantConfiguration!.Status);
        Assert.False(next.TenantConfiguration.IsDefault);
        Assert.Equal("client-a", next.ReceivingConfiguration!.MerchantId);
        var read = await service.Handle(new GetMerchantConfigurationQuery(store.PayOs, Tenant), default);
        Assert.Equal(next.TenantConfiguration, read.TenantConfiguration);
        Assert.Equal(next.ReceivingConfiguration, read.ReceivingConfiguration);
        Assert.Equal("client-a", config.DestinationReference); Assert.True(config.IsDefault);
        Assert.Equal(ActiveStatus.INACTIVE, store.Configurations.Single(x => x.TenantPaymentConfigurationId == next.TenantPaymentConfigurationId).Status);
        var source = new MerchantCredentialSource(store, Cipher());
        var original = await source.PayOsAsync(config.SecretReference!, default);
        Assert.Equal("client-a", original!.ClientId); Assert.Equal("fixture-api", original.ApiKey);
        Assert.Equal("[REDACTED]", original.ToString());
    }
    [Theory]
    [InlineData("ASSOCIATION_ADMIN")]
    [InlineData("BUSINESS_OWNER")]
    public async Task NonSuperAdmin_CannotReadOrWritePlatformMerchant(string role)
    {
        var store = new Store(); var service = Service(store, role, Tenant);
        Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.Handle(new GetMerchantConfigurationQuery(store.PayOs, null), default))).Status);
        Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant()), default))).Status);
        Assert.Equal(0, store.Reads); Assert.Empty(store.Credentials);
    }
    [Fact]
    public async Task ForeignTenant_DeniedBeforeReadingCredentials()
    {
        var store = new Store(); var service = Service(store, "ASSOCIATION_ADMIN", Tenant);
        Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.Handle(new GetMerchantConfigurationQuery(store.PayOs, Guid.NewGuid()), default))).Status);
        Assert.Equal(0, store.Reads);
    }
    [Fact]
    public async Task NewMerchant_RequiresAllKeys_RejectsInvalidMerchantAndStaleVersion()
    {
        var store = new Store(); var service = Service(store);
        Assert.Equal(400, (await Assert.ThrowsAsync<BillingException>(() => service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null,
            new() { MerchantId = "merchant-a" }), default))).Status);
        Assert.Empty(store.Credentials);
        var saved = await service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant()), default);
        foreach (var invalid in new[] {
            new MerchantConfigurationInput { MerchantId = "merchant-b", ExpectedVersion = saved.Version },
            new MerchantConfigurationInput { MerchantId = new string('a', 101), ExpectedVersion = saved.Version },
            new MerchantConfigurationInput { MerchantId = "bad id", ExpectedVersion = saved.Version }
        }) Assert.Equal(400, (await Assert.ThrowsAsync<BillingException>(() => service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, invalid), default))).Status);
        Assert.Equal(409, (await Assert.ThrowsAsync<BillingException>(() => service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant()), default))).Status);
        Assert.Single(store.Credentials); Assert.True(store.Credentials.Single().IsCurrent);
    }
    [Fact]
    public async Task Encryption_FailsClosedAndAuthenticatedEnvelopeIsBoundToOwnerAndMerchant()
    {
        var store = new Store(); var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));
        var missing = new MerchantConfigurationService(actor, store, new MerchantCipher(new ConfigurationBuilder().Build()), TimeProvider.System);
        Assert.Equal("MERCHANT_ENCRYPTION_UNAVAILABLE", (await Assert.ThrowsAsync<BillingException>(() => missing.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant()), default))).Code);
        Assert.Empty(store.Credentials);
        await Service(store).Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant()), default);
        var c = store.Credentials.Single(); c.ScopeId = Tenant;
        Assert.Equal("MERCHANT_ENCRYPTION_UNAVAILABLE", Assert.Throws<BillingException>(() => Cipher().Unprotect(c)).Code);
        c.ScopeId = Guid.Empty; c.CredentialCiphertext[^1] ^= 1;
        Assert.Throws<BillingException>(() => Cipher().Unprotect(c));
    }
    [Fact]
    public async Task ManagedReference_IsBoundToItsOwnConfigurationAndDecryptsOnlyItsKeys()
    {
        var store = new Store(); await Service(store).Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant()), default);
        var c = store.Credentials.Single(); var source = new MerchantCredentialSource(store, Cipher());
        Assert.Throws<BillingException>(() => MerchantReferences.Bind(c, PaymentProvider.PAYOS, "merchant-a", Guid.NewGuid()));
        Assert.Equal("fixture-checksum", (await source.PayOsAsync(MerchantReferences.Of(c.MerchantCredentialId), default))!.ChecksumKey);
        Assert.Equal(422, (await Assert.ThrowsAsync<BillingException>(() => source.PayOsAsync(MerchantReferences.Of(Guid.NewGuid()), default))).Status);
    }
    [Fact]
    public async Task LegacyReference_MustBeExplicitlyOwnedByTheTenant_NotPlatformOrForeignTenant()
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["PayOSCredentials:fixture:Reference"] = "secret://fixture/legacy"
        }).Build();
        var source = new MerchantCredentialSource(new Store(), Cipher(), settings);
        Assert.Equal("TENANT_MERCHANT_SCOPE_NOT_CONFIGURED", (await Assert.ThrowsAsync<BillingException>(() =>
            source.AuthorizeLegacyTenantAsync("secret://fixture/legacy",PaymentProvider.PAYOS,Tenant,default))).Code);
        settings["PayOSCredentials:fixture:TenantId"] = Guid.NewGuid().ToString("D");
        await Assert.ThrowsAsync<BillingException>(() => source.AuthorizeLegacyTenantAsync("secret://fixture/legacy",PaymentProvider.PAYOS,Tenant,default));
        settings["PayOSCredentials:fixture:TenantId"] = Tenant.ToString("D");
        await source.AuthorizeLegacyTenantAsync("secret://fixture/legacy",PaymentProvider.PAYOS,Tenant,default);
    }
    [Fact]
    public async Task SavedMerchants_RegisterTheWebhookAfterCommit_AndResaveRetriesAfterFailure()
    {
        var store = new Store(); var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));
        var webhooks = new Webhooks(store) { Result = WebhookRegistration.Rejected };
        var service = new MerchantConfigurationService(actor, store, Cipher(), TimeProvider.System, webhooks);
        var saved = await service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant()), default);
        Assert.Equal(WebhookRegistration.Rejected, saved.WebhookStatus);
        Assert.Equal((PaymentProvider.PAYOS, "merchant-a", "fixture-api", 1), (webhooks.Provider, webhooks.Merchant, webhooks.Keys!.ApiKey, webhooks.SavedCredentials));
        Assert.True(store.Credentials.Single().IsCurrent);

        webhooks.Result = WebhookRegistration.Registered;
        var retried = await service.Handle(new SaveMerchantConfigurationCommand(store.PayOs, null,
            new() { MerchantId = "merchant-a", ExpectedVersion = saved.Version }), default);
        Assert.Equal(WebhookRegistration.Registered, retried.WebhookStatus);
        Assert.Equal("fixture-checksum", Cipher().Unprotect(store.Credentials.Single(x => x.IsCurrent)).ChecksumKey);
        Assert.Equal(2, webhooks.Calls);
        Assert.Equal(WebhookRegistration.NotConfigured,
            (await Service(store).Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant(retried.Version)), default)).WebhookStatus);
    }
    [Fact]
    public async Task Receiving_state_excludes_inactive_history_and_other_tenants()
    {
        var store = new Store();
        store.Configurations.Add(new() { TenantPaymentConfigurationId = Guid.NewGuid(), TenantId = Tenant,
            PaymentChannelId = store.PayOs, DestinationReference = "historical-demo", Status = ActiveStatus.INACTIVE });
        store.Configurations.Add(new() { TenantPaymentConfigurationId = Guid.NewGuid(), TenantId = Guid.NewGuid(),
            PaymentChannelId = store.PayOs, DestinationReference = "foreign-account", Status = ActiveStatus.ACTIVE, IsDefault = true });
        var view = await Service(store, "ASSOCIATION_ADMIN", Tenant).Handle(new GetMerchantConfigurationQuery(store.PayOs, Tenant), default);
        Assert.False(view.CredentialConfigured); Assert.Null(view.TenantConfiguration); Assert.Null(view.ReceivingConfiguration);
        Assert.DoesNotContain("historical-demo", JsonSerializer.Serialize(view));
        Assert.DoesNotContain("foreign-account", JsonSerializer.Serialize(view));
    }
    [Fact]
    public async Task Platform_merchant_does_not_include_tenant_receiving_state()
    {
        var store = new Store();
        var view = await Service(store).Handle(new SaveMerchantConfigurationCommand(store.PayOs, null, Merchant()), default);
        Assert.Null(view.TenantConfiguration); Assert.Null(view.ReceivingConfiguration);
    }
    private sealed class Webhooks(Store store) : IWebhookRegistrar
    {
        public string Result { get; set; } = WebhookRegistration.Registered;
        public int Calls { get; private set; }
        public int SavedCredentials { get; private set; }
        public PaymentProvider Provider { get; private set; }
        public string? Merchant { get; private set; }
        public MerchantSecrets? Keys { get; private set; }
        public Task<string> RegisterAsync(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct)
        {
            Calls++; SavedCredentials = store.Credentials.Count; Provider = provider; Merchant = merchant; Keys = keys;
            return Task.FromResult(Result);
        }
    }
    [Fact]
    public async Task SameClientAcrossUnitsIsAllowedAndWarnedWithoutReturningOtherUnits()
    {
        var store = new Store(); var tenantA = Guid.NewGuid(); var tenantB = Guid.NewGuid();
        var first = await Service(store, "ASSOCIATION_ADMIN", tenantA).Handle(new SaveMerchantConfigurationCommand(store.PayOs, tenantA,
            new() { MerchantId = "shared-client", ApiKey = "synthetic-api", ChecksumKey = "synthetic-checksum" }), default);
        Assert.False(first.SharedWithOtherUnits);
        var second = await Service(store, "ASSOCIATION_ADMIN", tenantB).Handle(new SaveMerchantConfigurationCommand(store.PayOs, tenantB,
            new() { MerchantId = "shared-client", ApiKey = "synthetic-api", ChecksumKey = "synthetic-checksum" }), default);
        Assert.True(second.SharedWithOtherUnits);
        var platform = await Service(store, "SUPER_ADMIN").Handle(new SaveMerchantConfigurationCommand(store.PayOs, null,
            new() { MerchantId = "shared-client", ApiKey = "synthetic-api", ChecksumKey = "synthetic-checksum" }), default);
        Assert.True(platform.SharedWithOtherUnits);
        Assert.True((await Service(store, "ASSOCIATION_ADMIN", tenantA).Handle(new GetMerchantConfigurationQuery(store.PayOs, tenantA), default)).SharedWithOtherUnits);
        Assert.Equal(3, store.Credentials.Count);
    }
    private sealed class Store : IMerchantStore
    {
        public Guid PayOs { get; } = Guid.NewGuid();
        public List<MerchantCredential> Credentials { get; } = [];
        public List<TenantPaymentConfiguration> Configurations { get; } = [];
        public int Reads { get; private set; }
        public Task<T> InScopeTransactionAsync<T>(Guid id, Func<Task<T>> action, CancellationToken ct) => action();
        public Task<PaymentChannel?> ChannelAsync(Guid id, CancellationToken ct) { Reads++; return Task.FromResult<PaymentChannel?>(id == PayOs ? new() {
            PaymentChannelId = id, ProviderCode = PaymentProvider.PAYOS,
            Code = "PAYOS", ChannelType = PaymentChannelType.ONLINE_GATEWAY
        } : null); }
        public Task<MerchantCredential?> CurrentAsync(string type, Guid scope, Guid channel, CancellationToken ct) { Reads++; return Task.FromResult(Credentials.SingleOrDefault(x => x.ScopeType == type && x.ScopeId == scope && x.PaymentChannelId == channel && x.IsCurrent)); }
        public Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider p, CancellationToken ct) => Task.FromResult(Credentials.SingleOrDefault(x => x.ScopeType == "PLATFORM" && x.ProviderCode == p && x.IsCurrent));
        public Task<bool> SharedAsync(PaymentProvider provider, string merchant, string scopeType, Guid scopeId, CancellationToken ct) =>
            Task.FromResult(Credentials.Any(c => c.ProviderCode == provider && c.MerchantId == merchant && c.IsCurrent && (c.ScopeType != scopeType || c.ScopeId != scopeId)));
        public Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(Credentials.SingleOrDefault(x => x.MerchantCredentialId == id));
        public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, Guid tenant, CancellationToken ct) => Task.FromResult(Configurations.SingleOrDefault(x => x.TenantPaymentConfigurationId == id && x.TenantId == tenant));
        public Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct) =>
            Task.FromResult(Configurations.SingleOrDefault(x => x.TenantId == tenant && x.IsDefault && x.Status == ActiveStatus.ACTIVE));
        public void Add(MerchantCredential c) => Credentials.Add(c);
        public void Add(TenantPaymentConfiguration c) => Configurations.Add(c);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
