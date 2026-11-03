using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Application.Features.PaymentChannels.Commands.SetPaymentChannel;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PaymentChannels.Commands;

// FN-050-02 Activate or deactivate payment channel
public sealed class SetPaymentChannelTests
{
    private readonly PaymentChannel _active = Make.PayOsChannel();
    private readonly PaymentChannel _inactive = Make.PayOsChannel(ActiveStatus.INACTIVE);

    private Task<PaymentChannelView> Set(Guid channel, bool active, BillingIdentity? who = null, IMerchantReadiness? readiness = null) =>
        new SetPaymentChannelCommandHandler(Who.Actor(who ?? Who.SuperAdmin()), new ChannelAdminStore(_active, _inactive), readiness)
            .Handle(new SetPaymentChannelCommand(channel, active), default);

    [Fact, UnitCase("FN-050-02", "UTCID01", "N", Pre = "Channel A ACTIVE, channel B INACTIVE", Input = "activate B", Return = "B ACTIVE; A switched to INACTIVE")]
    public async Task FN050_02_UTCID01_ActivatingOneChannelSwitchesTheOther()
    {
        var view = await Set(_inactive.PaymentChannelId, true);

        Assert.Equal(ActiveStatus.ACTIVE, view.Status);
        Assert.Equal(ActiveStatus.INACTIVE, _active.Status);
    }

    [Fact, UnitCase("FN-050-02", "UTCID02", "N", Pre = "Channel A ACTIVE", Input = "deactivate A", Return = "A INACTIVE")]
    public async Task FN050_02_UTCID02_Deactivates() => Assert.Equal(ActiveStatus.INACTIVE, (await Set(_active.PaymentChannelId, false)).Status);

    [Fact, UnitCase("FN-050-02", "UTCID03", "A", Pre = "Super admin", Input = "unknown channel id", Return = "No change", Exception = "BillingException 404 PAYMENT_CHANNEL_NOT_FOUND")]
    public Task FN050_02_UTCID03_UnknownChannel() => Expect.Failure(() => Set(Guid.NewGuid(), true), "PAYMENT_CHANNEL_NOT_FOUND");

    [Fact, UnitCase("FN-050-02", "UTCID04", "A", Pre = "Platform merchant keys not ready", Input = "activate B", Return = "A stays ACTIVE",
        Exception = "BillingException 422 PLATFORM_MERCHANT_NOT_READY")]
    public async Task FN050_02_UTCID04_NotReadyKeepsCurrentChannel()
    {
        await Expect.Failure(() => Set(_inactive.PaymentChannelId, true, readiness: new Readiness("PLATFORM_MERCHANT_NOT_READY")), "PLATFORM_MERCHANT_NOT_READY");
        Assert.Equal(ActiveStatus.ACTIVE, _active.Status);
    }

    [Fact, UnitCase("FN-050-02", "UTCID05", "A", Pre = "Association admin", Input = "activate B", Return = "No change", Exception = "BillingException 403 PAYMENT_CHANNEL_ADMIN_FORBIDDEN")]
    public Task FN050_02_UTCID05_OnlySuperAdmin() =>
        Expect.Failure(() => Set(_inactive.PaymentChannelId, true, Who.Association(Guid.NewGuid())), "PAYMENT_CHANNEL_ADMIN_FORBIDDEN");

    [Fact, UnitCase("FN-050-02", "UTCID06", "B", Pre = "Super admin", Input = "channelId = empty GUID", Return = "No change", Exception = "BillingException 400 INVALID_PAYMENT_CHANNEL_ID")]
    public Task FN050_02_UTCID06_EmptyChannelId() => Expect.Failure(() => Set(Guid.Empty, true), "INVALID_PAYMENT_CHANNEL_ID");
}
