using BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Commands.SaveConfiguration;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Queries.GetConfiguration;
using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;
/// <summary>FN-050 platform payment channel and FN-051 association receiving account.</summary>
public sealed partial class ConfigurationTests
{
    private static readonly DateTimeOffset T0 = Time.T0;
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly MerchantStore _merchants = new();
    private readonly PaymentChannel _payos = Make.PayOsChannel();
    public ConfigurationTests() => _merchants.Channels[_payos.PaymentChannelId] = _payos;
    private MerchantConfigurationHandlers Merchants(BillingIdentity? who) => new(Who.Actor(who), _merchants, new FakeCipher(), new FixedClock(T0));
    private static MerchantConfigurationInput Keys(string merchant = "MERCHANT-01", string? api = "api-key-01", string? checksum = "checksum-01", Guid? version = null) => new()
    {
        MerchantId = merchant,
        ApiKey = api,
        ChecksumKey = checksum,
        ExpectedVersion = version
    };
    private static async Task<string> Code(Func<Task> action) => (await Assert.ThrowsAsync<BillingException>(action)).Code;
    // FN-050-01 Set up platform receiving account
    [Fact, UnitCase("FN-050-01", "UTCID01", "N", Pre = "Super admin; PayOS channel exists; no platform merchant yet", Input = "merchantId=MERCHANT-01; apiKey; checksumKey", Return = "View: MerchantId=MERCHANT-01, CredentialConfigured=true, WebhookStatus=NOT_CONFIGURED")]
    public async Task FN050_01_UTCID01_SavePlatform()
    {
        var view = await Merchants(Who.SuperAdmin()).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, null, Keys()), default);
        Assert.Equal("MERCHANT-01", view.MerchantId);
        Assert.True(view.CredentialConfigured);
        Assert.Equal(WebhookRegistration.NotConfigured, view.WebhookStatus);
        Assert.Equal("PLATFORM", Assert.Single(_merchants.Credentials).ScopeType);
    }

    [Fact, UnitCase("FN-050-01", "UTCID02", "A", Pre = "Association admin of T1", Input = "save platform merchant", Return = "Nothing saved", Exception = "BillingException 403 MERCHANT_ADMINISTRATION_FORBIDDEN")]
    public async Task FN050_01_UTCID02_NotSuperAdmin()
    {
        Assert.Equal("MERCHANT_ADMINISTRATION_FORBIDDEN", await Code(() => Merchants(Who.Association(_tenant)).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, null, Keys()), default)));
        Assert.Empty(_merchants.Credentials);
    }

    [Fact, UnitCase("FN-050-01", "UTCID03", "A", Pre = "Super admin", Input = "merchantId='bad id!'", Return = "Nothing saved", Exception = "BillingException 400 INVALID_MERCHANT_ID")]
    public async Task FN050_01_UTCID03_BadMerchantId() => Assert.Equal("INVALID_MERCHANT_ID", await Code(() => Merchants(Who.SuperAdmin()).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, null, Keys("bad id!")), default)));
    [Fact, UnitCase("FN-050-01", "UTCID04", "A", Pre = "Platform merchant already saved (version V1)", Input = "save again with expectedVersion = null (stale)", Return = "Original kept", Exception = "BillingException 409 MERCHANT_CONFIGURATION_CHANGED")]
    public async Task FN050_01_UTCID04_StaleVersion()
    {
        var service = Merchants(Who.SuperAdmin());
        await service.Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, null, Keys()), default);
        Assert.Equal("MERCHANT_CONFIGURATION_CHANGED", await Code(() => service.Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, null, Keys("MERCHANT-02")), default)));
    }

    [Fact, UnitCase("FN-050-01", "UTCID05", "B", Pre = "Super admin; no previous keys", Input = "apiKey length 257 characters", Return = "Nothing saved", Exception = "BillingException 400 MERCHANT_CREDENTIAL_REQUIRED")]
    public async Task FN050_01_UTCID05_KeyTooLong() => Assert.Equal("MERCHANT_CREDENTIAL_REQUIRED", await Code(() => Merchants(Who.SuperAdmin()).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, null, Keys(api: new string ('k', 257))), default)));
    [Fact, UnitCase("FN-050-01", "UTCID06", "N", Pre = "Merchant input holding secret keys", Input = "write input to log (ToString)", Return = "'[REDACTED]'")]
    public void FN050_01_UTCID06_Redacted() => Assert.Equal("[REDACTED]", Keys().ToString());
    // FN-050-02 Activate or deactivate payment channel
    private (SetPaymentChannelCommandHandler Service, PaymentChannel Old, PaymentChannel New) Channels(BillingIdentity who, IMerchantReadiness? readiness = null, string code = "PAYOS")
    {
        var old = Make.PayOsChannel();
        var next = Make.PayOsChannel(ActiveStatus.INACTIVE, code);
        var(store, setup) = Stub<IPaymentChannelAdministrationStore>.Create();
        setup.On(nameof(IPaymentChannelAdministrationStore.ListAsync), _ => Task.FromResult<IReadOnlyList<PaymentChannel>>([old, next])).On(nameof(IPaymentChannelAdministrationStore.SaveAsync), _ => Task.CompletedTask).On(nameof(IPaymentChannelAdministrationStore.InGlobalTransactionAsync), args => ((Delegate)args[0]!).DynamicInvoke());
        return (new SetPaymentChannelCommandHandler(Who.Actor(who), store, readiness), old, next);
    }

    [Fact, UnitCase("FN-050-02", "UTCID01", "N", Pre = "Channel A ACTIVE, channel B INACTIVE", Input = "activate B", Return = "B ACTIVE; A switched to INACTIVE")]
    public async Task FN050_02_UTCID01_Activate()
    {
        var(service, old, next) = Channels(Who.SuperAdmin());
        var view = await service.Handle(new SetPaymentChannelCommand(next.PaymentChannelId, true), default);
        Assert.Equal(ActiveStatus.ACTIVE, view.Status);
        Assert.Equal(ActiveStatus.INACTIVE, old.Status);
    }

    [Fact, UnitCase("FN-050-02", "UTCID02", "N", Pre = "Channel A ACTIVE", Input = "deactivate A", Return = "A INACTIVE")]
    public async Task FN050_02_UTCID02_Deactivate()
    {
        var(service, old, _) = Channels(Who.SuperAdmin());
        Assert.Equal(ActiveStatus.INACTIVE, (await service.Handle(new SetPaymentChannelCommand(old.PaymentChannelId, false), default)).Status);
    }

    [Fact, UnitCase("FN-050-02", "UTCID03", "A", Pre = "Super admin", Input = "unknown channel id", Return = "No change", Exception = "BillingException 404 PAYMENT_CHANNEL_NOT_FOUND")]
    public async Task FN050_02_UTCID03_NotFound() => Assert.Equal("PAYMENT_CHANNEL_NOT_FOUND", await Code(() => Channels(Who.SuperAdmin()).Service.Handle(new SetPaymentChannelCommand(Guid.NewGuid(), true), default)));
    [Fact, UnitCase("FN-050-02", "UTCID04", "A", Pre = "Channel B has unsupported code PAYOS_QR", Input = "activate B", Return = "No change", Exception = "BillingException 409 PAYMENT_CHANNEL_UNSUPPORTED")]
    public async Task FN050_02_UTCID04_Unsupported()
    {
        var(service, old, next) = Channels(Who.SuperAdmin(), code: "PAYOS_QR");
        Assert.Equal("PAYMENT_CHANNEL_UNSUPPORTED", await Code(() => service.Handle(new SetPaymentChannelCommand(next.PaymentChannelId, true), default)));
        Assert.Equal(ActiveStatus.ACTIVE, old.Status);
    }

    [Fact, UnitCase("FN-050-02", "UTCID05", "A", Pre = "Platform merchant keys not ready", Input = "activate B", Return = "A stays ACTIVE", Exception = "BillingException 422 PLATFORM_MERCHANT_NOT_READY")]
    public async Task FN050_02_UTCID05_NotReady()
    {
        var(service, old, next) = Channels(Who.SuperAdmin(), new Readiness("PLATFORM_MERCHANT_NOT_READY"));
        Assert.Equal("PLATFORM_MERCHANT_NOT_READY", await Code(() => service.Handle(new SetPaymentChannelCommand(next.PaymentChannelId, true), default)));
        Assert.Equal(ActiveStatus.ACTIVE, old.Status);
    }

    [Fact, UnitCase("FN-050-02", "UTCID06", "A", Pre = "Association admin of T1", Input = "activate B", Return = "No change", Exception = "BillingException 403 PAYMENT_CHANNEL_ADMIN_FORBIDDEN")]
    public async Task FN050_02_UTCID06_Forbidden()
    {
        var(service, _, next) = Channels(Who.Association(_tenant));
        Assert.Equal("PAYMENT_CHANNEL_ADMIN_FORBIDDEN", await Code(() => service.Handle(new SetPaymentChannelCommand(next.PaymentChannelId, true), default)));
    }

    [Fact, UnitCase("FN-050-02", "UTCID07", "B", Pre = "Super admin", Input = "channelId = Guid.Empty", Return = "No change", Exception = "BillingException 400 INVALID_PAYMENT_CHANNEL_ID")]
    public async Task FN050_02_UTCID07_EmptyId() => Assert.Equal("INVALID_PAYMENT_CHANNEL_ID", await Code(() => Channels(Who.SuperAdmin()).Service.Handle(new SetPaymentChannelCommand(Guid.Empty, true), default)));
    // FN-051-01 View and configure association receiving account
    [Fact, UnitCase("FN-051-01", "UTCID01", "N", Pre = "Association admin of T1; no receiving account", Input = "merchantId=MERCHANT-T1 with keys", Return = "Tenant configuration created INACTIVE, not default; secret stored as merchant reference")]
    public async Task FN051_01_UTCID01_SaveTenant()
    {
        var view = await Merchants(Who.Association(_tenant)).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, _tenant, Keys("MERCHANT-T1")), default);
        var config = Assert.Single(_merchants.Configurations);
        Assert.Equal(ActiveStatus.INACTIVE, config.Status);
        Assert.False(config.IsDefault);
        Assert.StartsWith(MerchantReferences.Prefix, config.SecretReference);
        Assert.Equal(config.TenantPaymentConfigurationId, view.TenantPaymentConfigurationId);
    }

    [Fact, UnitCase("FN-051-01", "UTCID02", "N", Pre = "Tenant T1 merchant MERCHANT-T1 saved", Input = "GET configuration for T1", Return = "MerchantId shown, CredentialConfigured=true, no key values in the view")]
    public async Task FN051_01_UTCID02_View()
    {
        var service = Merchants(Who.Association(_tenant));
        await service.Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, _tenant, Keys("MERCHANT-T1")), default);
        var view = await service.Handle(new GetMerchantConfigurationQuery(_payos.PaymentChannelId, _tenant), default);
        Assert.Equal("MERCHANT-T1", view.MerchantId);
        Assert.DoesNotContain("api-key-01", view.ToString());
    }

    [Fact, UnitCase("FN-051-01", "UTCID03", "A", Pre = "Association admin of T2", Input = "save receiving account for T1", Return = "Nothing saved", Exception = "BillingException 403 TENANT_ADMINISTRATION_FORBIDDEN")]
    public async Task FN051_01_UTCID03_OtherTenant() => Assert.Equal("TENANT_ADMINISTRATION_FORBIDDEN", await Code(() => Merchants(Who.Association(Guid.NewGuid())).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, _tenant, Keys()), default)));
    [Fact, UnitCase("FN-051-01", "UTCID04", "A", Pre = "Custom staff of T1", Input = "save receiving account for T1", Return = "Nothing saved", Exception = "BillingException 403 TENANT_ADMINISTRATION_FORBIDDEN")]
    public async Task FN051_01_UTCID04_Custom() => Assert.Equal("TENANT_ADMINISTRATION_FORBIDDEN", await Code(() => Merchants(Who.Custom(_tenant)).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, _tenant, Keys()), default)));
    [Fact, UnitCase("FN-051-01", "UTCID05", "B", Pre = "Association admin of T1", Input = "merchantId length = 100", Return = "Configuration saved")]
    public async Task FN051_01_UTCID05_Merchant100() => Assert.Equal(100, (await Merchants(Who.Association(_tenant)).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, _tenant, Keys(new string ('M', 100))), default)).MerchantId!.Length);
    [Fact, UnitCase("FN-051-01", "UTCID06", "B", Pre = "Association admin of T1", Input = "merchantId length = 101", Return = "Nothing saved", Exception = "BillingException 400 INVALID_MERCHANT_ID")]
    public async Task FN051_01_UTCID06_Merchant101() => Assert.Equal("INVALID_MERCHANT_ID", await Code(() => Merchants(Who.Association(_tenant)).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, _tenant, Keys(new string ('M', 101))), default)));
    // FN-051-02 Activate, deactivate and view receiving status
    private readonly ConfigurationStore _configs = new();
    private BillingConfigurationService Settings(IMerchantReadiness? readiness = null, BillingIdentity? who = null)
    {
        _configs.Channels[_payos.PaymentChannelId] = _payos;
        return new BillingConfigurationService(_configs, Who.Actor(who ?? Who.Association(_tenant)), new FixedClock(T0), readiness);
    }

    private TenantPaymentConfiguration AddConfig(bool active, bool isDefault)
    {
        var config = Make.DefaultConfiguration(_tenant, _payos.PaymentChannelId, active, isDefault);
        _configs.Configurations.Add(config);
        return config;
    }

    [Fact, UnitCase("FN-051-02", "UTCID01", "N", Pre = "Saved configuration INACTIVE; merchant ready", Input = "activate", Return = "Status ACTIVE")]
    public async Task FN051_02_UTCID01_Activate()
    {
        var service = Settings(new Readiness());
        Assert.Equal(ActiveStatus.ACTIVE, (await service.ConfigurationStatusAsync(_tenant, AddConfig(false, false).TenantPaymentConfigurationId, true, default)).Status);
    }

    [Fact, UnitCase("FN-051-02", "UTCID02", "N", Pre = "Config X default; config Y ACTIVE not default", Input = "set Y as default", Return = "Y default; X no longer default")]
    public async Task FN051_02_UTCID02_SetDefault()
    {
        var service = Settings();
        var x = AddConfig(true, true);
        var y = AddConfig(true, false);
        Assert.True((await service.DefaultAsync(_tenant, y.TenantPaymentConfigurationId, default)).IsDefault);
        Assert.False(x.IsDefault);
    }

    [Fact, UnitCase("FN-051-02", "UTCID03", "A", Pre = "Config still INACTIVE", Input = "set as default", Return = "Not default", Exception = "BillingException 409 DEFAULT_CONFIGURATION_NOT_ACTIVE")]
    public async Task FN051_02_UTCID03_DefaultInactive()
    {
        var service = Settings();
        var config = AddConfig(false, false);
        Assert.Equal("DEFAULT_CONFIGURATION_NOT_ACTIVE", await Code(() => service.DefaultAsync(_tenant, config.TenantPaymentConfigurationId, default)));
    }

    [Fact, UnitCase("FN-051-02", "UTCID04", "N", Pre = "Config ACTIVE and default", Input = "deactivate", Return = "Status INACTIVE; IsDefault=false (stops receiving)")]
    public async Task FN051_02_UTCID04_Deactivate()
    {
        var service = Settings();
        var view = await service.ConfigurationStatusAsync(_tenant, AddConfig(true, true).TenantPaymentConfigurationId, false, default);
        Assert.Equal(ActiveStatus.INACTIVE, view.Status);
        Assert.False(view.IsDefault);
    }

    [Fact, UnitCase("FN-051-02", "UTCID05", "A", Pre = "Merchant keys rejected by PayOS readiness check", Input = "activate", Return = "Status stays INACTIVE", Exception = "BillingException 422 TENANT_MERCHANT_NOT_READY")]
    public async Task FN051_02_UTCID05_NotReady()
    {
        var service = Settings(new Readiness("TENANT_MERCHANT_NOT_READY"));
        var config = AddConfig(false, false);
        Assert.Equal("TENANT_MERCHANT_NOT_READY", await Code(() => service.ConfigurationStatusAsync(_tenant, config.TenantPaymentConfigurationId, true, default)));
        Assert.Equal(ActiveStatus.INACTIVE, config.Status);
    }

    [Fact, UnitCase("FN-051-02", "UTCID06", "A", Pre = "Configuration id not in tenant T1", Input = "activate random id", Return = "No change", Exception = "BillingException 404 TENANT_CONFIGURATION_NOT_FOUND")]
    public async Task FN051_02_UTCID06_NotFound() => Assert.Equal("TENANT_CONFIGURATION_NOT_FOUND", await Code(() => Settings().ConfigurationStatusAsync(_tenant, Guid.NewGuid(), true, default)));
}
