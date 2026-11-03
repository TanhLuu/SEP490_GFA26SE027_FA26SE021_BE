using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Create;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Update;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.TenantPaymentConfigurations.Commands;

// FN-051-01 View and configure association receiving account
public sealed class ReceivingAccountTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly ConfigurationStore _configs = new();
    private readonly PaymentChannel _payos = Make.PayOsChannel();

    public ReceivingAccountTests() => _configs.Channels[_payos.PaymentChannelId] = _payos;

    private TenantConfigurationActions Actions => new(_configs, _configs);

    private Task<TenantConfigurationView> Create(Guid? channel = null, string destination = "MERCHANT-T1") =>
        new CreateCommandHandler(Actions, _configs, Who.Actor(Who.Association(_tenant)), new FixedClock()).Handle(new CreateCommand(new TenantConfigurationCreate
        {
            TenantId = _tenant, PaymentChannelId = channel ?? _payos.PaymentChannelId, DestinationType = DestinationType.MERCHANT_ACCOUNT,
            DestinationReference = destination, SecretReference = "vault://payos/t1", VerificationMethod = VerificationMethod.WEBHOOK
        }), default);

    private Task<TenantConfigurationView> Update(Guid id, TenantConfigurationUpdate input) =>
        new UpdateCommandHandler(Actions, _configs, Who.Actor(Who.Association(_tenant)), new FixedClock()).Handle(new UpdateCommand(_tenant, id, input), default);

    [Fact, UnitCase("FN-051-01", "UTCID08", "N", Pre = "Association admin; PayOS channel supported", Input = "receiving account MERCHANT-T1", Return = "Saved INACTIVE, not default")]
    public async Task FN051_01_UTCID08_CreatesReceivingAccount()
    {
        var view = await Create();

        Assert.Equal(ActiveStatus.INACTIVE, view.Status);
        Assert.False(view.IsDefault);
    }

    [Fact, UnitCase("FN-051-01", "UTCID09", "A", Pre = "Channel with unsupported code PAYOS_QR", Input = "receiving account on that channel", Return = "Not saved",
        Exception = "BillingException 400 TENANT_PAYMENT_CHANNEL_UNSUPPORTED")]
    public Task FN051_01_UTCID09_UnsupportedChannel()
    {
        var qr = Make.PayOsChannel(code: "PAYOS_QR");
        _configs.Channels[qr.PaymentChannelId] = qr;
        return Expect.Failure(() => Create(qr.PaymentChannelId), "TENANT_PAYMENT_CHANNEL_UNSUPPORTED");
    }

    [Fact, UnitCase("FN-051-01", "UTCID10", "A", Pre = "Association admin", Input = "merchant reference 'bad ref!'", Return = "Not saved", Exception = "BillingException 400 INVALID_DESTINATION_REFERENCE")]
    public Task FN051_01_UTCID10_InvalidMerchantReference() => Expect.Failure(() => Create(destination: "bad ref!"), "INVALID_DESTINATION_REFERENCE");

    [Fact, UnitCase("FN-051-01", "UTCID11", "N", Pre = "Saved account MERCHANT-T1", Input = "change merchant to MERCHANT-T2", Return = "Merchant updated")]
    public async Task FN051_01_UTCID11_UpdatesMerchant()
    {
        var config = Make.Configuration(_tenant, _payos.PaymentChannelId, active: false, isDefault: false);
        _configs.Configurations.Add(config);

        var view = await Update(config.TenantPaymentConfigurationId, new TenantConfigurationUpdate { DestinationReference = "MERCHANT-T2", VerificationMethod = VerificationMethod.WEBHOOK });

        Assert.Equal("MERCHANT-T2", view.DestinationReference);
    }

    [Fact, UnitCase("FN-051-01", "UTCID12", "A", Pre = "Saved account", Input = "clear the secret and set a new one at once", Return = "Unchanged",
        Exception = "BillingException 400 CONFLICTING_SECRET_REFERENCE")]
    public Task FN051_01_UTCID12_ClearAndSetSecretConflict() => Expect.Failure(() => Update(Guid.NewGuid(), new TenantConfigurationUpdate
    {
        DestinationReference = "MERCHANT-T2", SecretReference = "vault://payos/t2", ClearSecretReference = true, VerificationMethod = VerificationMethod.WEBHOOK
    }), "CONFLICTING_SECRET_REFERENCE");
}
