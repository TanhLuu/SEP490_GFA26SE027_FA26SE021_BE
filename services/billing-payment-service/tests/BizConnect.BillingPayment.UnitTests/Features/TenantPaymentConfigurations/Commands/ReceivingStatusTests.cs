using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Activate;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Default;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Deactivate;

namespace BizConnect.BillingPayment.UnitTests.Features.TenantPaymentConfigurations.Commands;

// FN-051-02 Activate, deactivate and view receiving status
public sealed class ReceivingStatusTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly ConfigurationStore _configs = new();
    private readonly PaymentChannel _payos = Make.PayOsChannel();

    public ReceivingStatusTests() => _configs.Channels[_payos.PaymentChannelId] = _payos;

    private TenantConfigurationActions Actions => new(_configs, _configs);
    private Application.Common.BillingActor Admin => Who.Actor(Who.Association(_tenant));

    private Task<TenantConfigurationView> Activate(Guid id, string? notReady = null) =>
        new ActivateCommandHandler(Actions, _configs, Admin, new FixedClock(), new Readiness(notReady)).Handle(new ActivateCommand(_tenant, id, true), default);
    private Task<TenantConfigurationView> Deactivate(Guid id) =>
        new DeactivateCommandHandler(Actions, _configs, Admin, new FixedClock(), new Readiness()).Handle(new DeactivateCommand(_tenant, id, false), default);
    private Task<TenantConfigurationView> SetDefault(Guid id) =>
        new DefaultCommandHandler(Actions, _configs, Admin, new FixedClock(), new Readiness()).Handle(new DefaultCommand(_tenant, id), default);

    private TenantPaymentConfiguration Add(bool active, bool isDefault)
    {
        var config = Make.Configuration(_tenant, _payos.PaymentChannelId, active, isDefault);
        _configs.Configurations.Add(config);
        return config;
    }

    [Fact, UnitCase("FN-051-02", "UTCID01", "N", Pre = "Saved account INACTIVE; merchant keys ready", Input = "activate", Return = "Status ACTIVE")]
    public async Task FN051_02_UTCID01_Activates() =>
        Assert.Equal(ActiveStatus.ACTIVE, (await Activate(Add(false, false).TenantPaymentConfigurationId)).Status);

    [Fact, UnitCase("FN-051-02", "UTCID02", "A", Pre = "PayOS rejects the merchant keys", Input = "activate", Return = "Status stays INACTIVE",
        Exception = "BillingException 422 TENANT_MERCHANT_NOT_READY")]
    public async Task FN051_02_UTCID02_NotReadyStaysInactive()
    {
        var config = Add(false, false);

        await Expect.Failure(() => Activate(config.TenantPaymentConfigurationId, "TENANT_MERCHANT_NOT_READY"), "TENANT_MERCHANT_NOT_READY");
        Assert.Equal(ActiveStatus.INACTIVE, config.Status);
    }

    [Fact, UnitCase("FN-051-02", "UTCID03", "A", Pre = "Account id not in this association", Input = "activate", Return = "No change",
        Exception = "BillingException 404 TENANT_CONFIGURATION_NOT_FOUND")]
    public Task FN051_02_UTCID03_UnknownAccount() => Expect.Failure(() => Activate(Guid.NewGuid()), "TENANT_CONFIGURATION_NOT_FOUND");

    [Fact, UnitCase("FN-051-02", "UTCID04", "N", Pre = "Account ACTIVE and default", Input = "deactivate", Return = "INACTIVE and no longer default (stops receiving)")]
    public async Task FN051_02_UTCID04_DeactivateStopsReceiving()
    {
        var view = await Deactivate(Add(true, true).TenantPaymentConfigurationId);

        Assert.Equal(ActiveStatus.INACTIVE, view.Status);
        Assert.False(view.IsDefault);
    }

    [Fact, UnitCase("FN-051-02", "UTCID05", "N", Pre = "Account X default; account Y ACTIVE", Input = "set Y as default", Return = "Y default; X no longer default")]
    public async Task FN051_02_UTCID05_SetDefaultMovesTheFlag()
    {
        var x = Add(true, true);
        var y = Add(true, false);

        Assert.True((await SetDefault(y.TenantPaymentConfigurationId)).IsDefault);
        Assert.False(x.IsDefault);
    }

    [Fact, UnitCase("FN-051-02", "UTCID06", "A", Pre = "Account still INACTIVE", Input = "set as default", Return = "Not default",
        Exception = "BillingException 409 DEFAULT_CONFIGURATION_NOT_ACTIVE")]
    public Task FN051_02_UTCID06_InactiveCannotBeDefault() =>
        Expect.Failure(() => SetDefault(Add(false, false).TenantPaymentConfigurationId), "DEFAULT_CONFIGURATION_NOT_ACTIVE");
}
