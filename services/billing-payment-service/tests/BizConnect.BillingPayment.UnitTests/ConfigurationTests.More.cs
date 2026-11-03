using BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Commands.SaveConfiguration;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Queries.GetConfiguration;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;
/// <summary>Additional FN-050/053 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class ConfigurationTests
{
    private Task<MerchantConfigurationView> SavePlatform(MerchantConfigurationInput input, BillingIdentity? who = null, Guid? channel = null) => Merchants(who ?? Who.SuperAdmin()).Handle(new SaveMerchantConfigurationCommand(channel ?? _payos.PaymentChannelId, null, input), default);
    private Task<MerchantConfigurationView> SaveTenant(MerchantConfigurationInput input, BillingIdentity? who = null) => Merchants(who ?? Who.Association(_tenant)).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, _tenant, input), default);
    // FN-050-01
    [Fact, UnitCase("FN-050-01", "UTCID07", "A", Pre = "Request without verified identity", Input = "save platform merchant", Return = "Nothing saved", Exception = "BillingException 401 UNAUTHENTICATED")]
    public async Task FN050_01_UTCID07_Unauthenticated()
    {
        var service = new MerchantConfigurationHandlers(Who.Actor(null), _merchants, new FakeCipher(), new FixedClock(T0));
        Assert.Equal("UNAUTHENTICATED", await Code(() => service.Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, null, Keys()), default)));
    }

    [Fact, UnitCase("FN-050-01", "UTCID08", "A", Pre = "Super admin", Input = "unknown payment channel id", Return = "Nothing saved", Exception = "BillingException 404 PAYMENT_CHANNEL_NOT_FOUND")]
    public async Task FN050_01_UTCID08_UnknownChannel() => Assert.Equal("PAYMENT_CHANNEL_NOT_FOUND", await Code(() => SavePlatform(Keys(), channel: Guid.NewGuid())));
    [Fact, UnitCase("FN-050-01", "UTCID09", "A", Pre = "Super admin", Input = "merchantId='   '", Return = "Nothing saved", Exception = "BillingException 400 INVALID_MERCHANT_ID")]
    public async Task FN050_01_UTCID09_BlankMerchant() => Assert.Equal("INVALID_MERCHANT_ID", await Code(() => SavePlatform(Keys("   "))));
    [Fact, UnitCase("FN-050-01", "UTCID10", "N", Pre = "Platform merchant MERCHANT-01 saved (version V1)", Input = "save MERCHANT-01 again with expectedVersion=V1 and empty keys", Return = "New current credential reusing the old keys; V1 no longer current")]
    public async Task FN050_01_UTCID10_KeepKeysOnUpdate()
    {
        var first = await SavePlatform(Keys());
        await SavePlatform(Keys(api: null, checksum: null, version: first.Version));
        Assert.Equal(2, _merchants.Credentials.Count);
        Assert.False(_merchants.Credentials[0].IsCurrent);
        Assert.Equal("api-key-01", new FakeCipher().Unprotect(_merchants.Credentials[1]).ApiKey);
    }

    [Fact, UnitCase("FN-050-01", "UTCID11", "A", Pre = "Super admin; no previous keys", Input = "checksumKey contains a line break", Return = "Nothing saved", Exception = "BillingException 400 MERCHANT_CREDENTIAL_REQUIRED")]
    public async Task FN050_01_UTCID11_ControlCharacterInKey() => Assert.Equal("MERCHANT_CREDENTIAL_REQUIRED", await Code(() => SavePlatform(Keys(checksum: "check\nsum"))));
    [Fact, UnitCase("FN-050-01", "UTCID12", "N", Pre = "Super admin", Input = "merchantId='  MERCHANT-01  '", Return = "MerchantId stored trimmed: MERCHANT-01")]
    public async Task FN050_01_UTCID12_MerchantTrimmed() => Assert.Equal("MERCHANT-01", (await SavePlatform(Keys("  MERCHANT-01  "))).MerchantId);
    [Fact, UnitCase("FN-050-01", "UTCID13", "A", Pre = "PayOS channel with unsupported code PAYOS_QR", Input = "save platform merchant on it", Return = "Nothing saved", Exception = "BillingException 409 PAYMENT_CHANNEL_UNSUPPORTED")]
    public async Task FN050_01_UTCID13_UnsupportedChannel()
    {
        var channel = Make.PayOsChannel(code: "PAYOS_QR");
        _merchants.Channels[channel.PaymentChannelId] = channel;
        Assert.Equal("PAYMENT_CHANNEL_UNSUPPORTED", await Code(() => SavePlatform(Keys(), channel: channel.PaymentChannelId)));
    }

    // FN-051-01
    [Fact, UnitCase("FN-051-01", "UTCID07", "A", Pre = "Association admin of T2", Input = "GET receiving account of T1", Return = "No data", Exception = "BillingException 403 TENANT_ADMINISTRATION_FORBIDDEN")]
    public async Task FN051_01_UTCID07_ViewOtherTenant() => Assert.Equal("TENANT_ADMINISTRATION_FORBIDDEN", await Code(() => Merchants(Who.Association(Guid.NewGuid())).Handle(new GetMerchantConfigurationQuery(_payos.PaymentChannelId, _tenant), default)));
    [Fact, UnitCase("FN-051-01", "UTCID08", "B", Pre = "Association admin of T1; nothing configured", Input = "GET configuration", Return = "MerchantId null; CredentialConfigured=false")]
    public async Task FN051_01_UTCID08_ViewEmpty()
    {
        var view = await Merchants(Who.Association(_tenant)).Handle(new GetMerchantConfigurationQuery(_payos.PaymentChannelId, _tenant), default);
        Assert.Null(view.MerchantId);
        Assert.False(view.CredentialConfigured);
    }

    [Fact, UnitCase("FN-051-01", "UTCID09", "A", Pre = "MERCHANT-T1 saved with keys", Input = "switch to MERCHANT-T2 with empty keys", Return = "Nothing saved (keys are never reused for another merchant)", Exception = "BillingException 400 MERCHANT_CREDENTIAL_REQUIRED")]
    public async Task FN051_01_UTCID09_NewMerchantNeedsKeys()
    {
        var first = await SaveTenant(Keys("MERCHANT-T1"));
        Assert.Equal("MERCHANT_CREDENTIAL_REQUIRED", await Code(() => SaveTenant(Keys("MERCHANT-T2", null, null, first.Version))));
    }

    [Fact, UnitCase("FN-051-01", "UTCID10", "N", Pre = "MERCHANT-T1 saved", Input = "save MERCHANT-T1 again with new keys and current version", Return = "Same tenant configuration reused (no second receiving account)")]
    public async Task FN051_01_UTCID10_SameMerchantReusesConfiguration()
    {
        var first = await SaveTenant(Keys("MERCHANT-T1"));
        var second = await SaveTenant(Keys("MERCHANT-T1", "api-key-02", "checksum-02", first.Version));
        Assert.Single(_merchants.Configurations);
        Assert.Equal(first.TenantPaymentConfigurationId, second.TenantPaymentConfigurationId);
    }

    [Fact, UnitCase("FN-051-01", "UTCID11", "A", Pre = "Business owner", Input = "save receiving account for T1", Return = "Nothing saved", Exception = "BillingException 403")]
    public async Task FN051_01_UTCID11_BusinessOwner()
    {
        Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => SaveTenant(Keys(), Who.Owner(Guid.NewGuid())))).Status);
        Assert.Empty(_merchants.Credentials);
    }

    [Fact, UnitCase("FN-051-01", "UTCID12", "N", Pre = "MERCHANT-SHARED already used by tenant T2", Input = "T1 saves MERCHANT-SHARED", Return = "Saved; SharedWithOtherUnits=true (warning shown)")]
    public async Task FN051_01_UTCID12_SharedMerchant()
    {
        var other = Guid.NewGuid();
        await Merchants(Who.Association(other)).Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, other, Keys("MERCHANT-SHARED")), default);
        Assert.True((await SaveTenant(Keys("MERCHANT-SHARED"))).SharedWithOtherUnits);
    }
}
