using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Commands.SaveConfiguration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.MerchantConfiguration.Commands;

public sealed class SaveMerchantConfigurationTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly MerchantStore _merchants = new();
    private readonly PaymentChannel _payos = Make.PayOsChannel();

    public SaveMerchantConfigurationTests() => _merchants.Channels[_payos.PaymentChannelId] = _payos;

    internal static MerchantConfigurationInput Keys(string merchant = "MERCHANT-01", string? api = "api-key-01", string? checksum = "checksum-01", Guid? version = null) =>
        new() { MerchantId = merchant, ApiKey = api, ChecksumKey = checksum, ExpectedVersion = version };

    private Task<MerchantConfigurationView> Save(BillingIdentity who, Guid? tenant, MerchantConfigurationInput input) =>
        new SaveMerchantConfigurationCommandHandler(Who.Actor(who), _merchants, _merchants, new FakeCipher(), new FixedClock())
            .Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, tenant, input), default);

    // FN-050-01 Set up platform receiving account
    [Fact, UnitCase("FN-050-01", "UTCID01", "N", Pre = "Super admin; PayOS channel exists; no platform merchant yet", Input = "merchantId=MERCHANT-01 with API and checksum keys",
        Return = "Platform credential saved; view shows MERCHANT-01, keys configured")]
    public async Task FN050_01_UTCID01_SavesPlatformMerchant()
    {
        var view = await Save(Who.SuperAdmin(), null, Keys());

        Assert.Equal("MERCHANT-01", view.MerchantId);
        Assert.True(view.CredentialConfigured);
        Assert.Equal("PLATFORM", Assert.Single(_merchants.Credentials).ScopeType);
    }

    [Fact, UnitCase("FN-050-01", "UTCID02", "A", Pre = "Association admin", Input = "save platform merchant", Return = "Nothing saved",
        Exception = "BillingException 403 MERCHANT_ADMINISTRATION_FORBIDDEN")]
    public async Task FN050_01_UTCID02_OnlySuperAdminSavesPlatformMerchant()
    {
        await Expect.Failure(() => Save(Who.Association(_tenant), null, Keys()), "MERCHANT_ADMINISTRATION_FORBIDDEN");
        Assert.Empty(_merchants.Credentials);
    }

    [Fact, UnitCase("FN-050-01", "UTCID03", "A", Pre = "Super admin", Input = "merchantId='bad id!'", Return = "Nothing saved", Exception = "BillingException 400 INVALID_MERCHANT_ID")]
    public Task FN050_01_UTCID03_InvalidMerchantIdIsRejected() => Expect.Failure(() => Save(Who.SuperAdmin(), null, Keys("bad id!")), "INVALID_MERCHANT_ID");

    [Fact, UnitCase("FN-050-01", "UTCID04", "A", Pre = "Platform merchant already saved", Input = "save again without the current version (stale)", Return = "Original kept",
        Exception = "BillingException 409 MERCHANT_CONFIGURATION_CHANGED")]
    public async Task FN050_01_UTCID04_StaleSaveIsRejected()
    {
        await Save(Who.SuperAdmin(), null, Keys());

        await Expect.Failure(() => Save(Who.SuperAdmin(), null, Keys("MERCHANT-02")), "MERCHANT_CONFIGURATION_CHANGED");
    }

    [Fact, UnitCase("FN-050-01", "UTCID05", "B", Pre = "Super admin; no previous keys", Input = "apiKey of 257 characters", Return = "Nothing saved",
        Exception = "BillingException 400 MERCHANT_CREDENTIAL_REQUIRED")]
    public Task FN050_01_UTCID05_OverlongKeyIsRejected() =>
        Expect.Failure(() => Save(Who.SuperAdmin(), null, Keys(api: new string('k', 257))), "MERCHANT_CREDENTIAL_REQUIRED");

    // FN-051-01 View and configure association receiving account
    [Fact, UnitCase("FN-051-01", "UTCID01", "N", Pre = "Association admin; no receiving account", Input = "merchantId=MERCHANT-T1 with keys",
        Return = "Receiving account created INACTIVE and not default")]
    public async Task FN051_01_UTCID01_SavesAssociationMerchant()
    {
        var view = await Save(Who.Association(_tenant), _tenant, Keys("MERCHANT-T1"));

        var config = Assert.Single(_merchants.Configurations);
        Assert.Equal(ActiveStatus.INACTIVE, config.Status);
        Assert.False(config.IsDefault);
        Assert.Equal(config.TenantPaymentConfigurationId, view.TenantPaymentConfigurationId);
    }

    [Fact, UnitCase("FN-051-01", "UTCID02", "A", Pre = "Admin of another association", Input = "save receiving account for T1", Return = "Nothing saved",
        Exception = "BillingException 403 TENANT_ADMINISTRATION_FORBIDDEN")]
    public Task FN051_01_UTCID02_OtherAssociationIsForbidden() =>
        Expect.Failure(() => Save(Who.Association(Guid.NewGuid()), _tenant, Keys()), "TENANT_ADMINISTRATION_FORBIDDEN");

    [Fact, UnitCase("FN-051-01", "UTCID03", "A", Pre = "Custom-role staff of T1", Input = "save receiving account", Return = "Nothing saved",
        Exception = "BillingException 403 TENANT_ADMINISTRATION_FORBIDDEN")]
    public Task FN051_01_UTCID03_CustomStaffIsForbidden() =>
        Expect.Failure(() => Save(Who.Custom(_tenant), _tenant, Keys()), "TENANT_ADMINISTRATION_FORBIDDEN");

    [Fact, UnitCase("FN-051-01", "UTCID04", "B", Pre = "Association admin", Input = "merchantId of 100 characters", Return = "Saved")]
    public async Task FN051_01_UTCID04_MerchantIdOf100IsAccepted() =>
        Assert.Equal(100, (await Save(Who.Association(_tenant), _tenant, Keys(new string('M', 100)))).MerchantId!.Length);

    [Fact, UnitCase("FN-051-01", "UTCID05", "B", Pre = "Association admin", Input = "merchantId of 101 characters", Return = "Nothing saved",
        Exception = "BillingException 400 INVALID_MERCHANT_ID")]
    public Task FN051_01_UTCID05_MerchantIdOf101IsRejected() =>
        Expect.Failure(() => Save(Who.Association(_tenant), _tenant, Keys(new string('M', 101))), "INVALID_MERCHANT_ID");

    [Fact, UnitCase("FN-050-01", "UTCID06", "A", Pre = "Super admin", Input = "unknown payment channel id", Return = "Nothing saved", Exception = "BillingException 404 PAYMENT_CHANNEL_NOT_FOUND")]
    public Task FN050_01_UTCID06_UnknownChannel() =>
        Expect.Failure(() => new SaveMerchantConfigurationCommandHandler(Who.Actor(Who.SuperAdmin()), _merchants, _merchants, new FakeCipher(), new FixedClock())
            .Handle(new SaveMerchantConfigurationCommand(Guid.NewGuid(), null, Keys()), default), "PAYMENT_CHANNEL_NOT_FOUND");

    [Fact, UnitCase("FN-050-01", "UTCID07", "N", Pre = "Platform merchant MERCHANT-01 saved", Input = "save MERCHANT-01 again with its version and empty keys",
        Return = "New current credential keeps the old keys; previous one no longer current")]
    public async Task FN050_01_UTCID07_UpdateKeepsExistingKeys()
    {
        var first = await Save(Who.SuperAdmin(), null, Keys());

        await Save(Who.SuperAdmin(), null, Keys(api: null, checksum: null, version: first.Version));

        Assert.Equal(2, _merchants.Credentials.Count);
        Assert.False(_merchants.Credentials[0].IsCurrent);
        Assert.Equal("api-key-01", new FakeCipher().Unprotect(_merchants.Credentials[1]).ApiKey);
    }
}
