using BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Commands.SaveConfiguration;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Queries.GetConfiguration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.BillingPayment.UnitTests.Features.MerchantConfiguration.Commands;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.MerchantConfiguration.Queries;

// FN-051-01 View and configure association receiving account
public sealed class GetMerchantConfigurationTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly MerchantStore _merchants = new();
    private readonly PaymentChannel _payos = Make.PayOsChannel();

    public GetMerchantConfigurationTests() => _merchants.Channels[_payos.PaymentChannelId] = _payos;

    private GetMerchantConfigurationQueryHandler Handler() => new(Who.Actor(Who.Association(_tenant)), _merchants, _merchants);

    [Fact, UnitCase("FN-051-01", "UTCID06", "N", Pre = "MERCHANT-T1 saved for the association", Input = "view receiving account",
        Return = "MerchantId shown; key values never in the view")]
    public async Task FN051_01_UTCID06_ShowsMerchantWithoutKeys()
    {
        await new SaveMerchantConfigurationCommandHandler(Who.Actor(Who.Association(_tenant)), _merchants, _merchants, new FakeCipher(), new FixedClock())
            .Handle(new SaveMerchantConfigurationCommand(_payos.PaymentChannelId, _tenant, SaveMerchantConfigurationTests.Keys("MERCHANT-T1")), default);

        var view = await Handler().Handle(new GetMerchantConfigurationQuery(_payos.PaymentChannelId, _tenant), default);

        Assert.Equal("MERCHANT-T1", view.MerchantId);
        Assert.DoesNotContain("api-key-01", view.ToString());
    }

    [Fact, UnitCase("FN-051-01", "UTCID07", "B", Pre = "Nothing configured yet", Input = "view receiving account", Return = "MerchantId empty; keys not configured")]
    public async Task FN051_01_UTCID07_EmptyWhenNothingConfigured()
    {
        var view = await Handler().Handle(new GetMerchantConfigurationQuery(_payos.PaymentChannelId, _tenant), default);

        Assert.Null(view.MerchantId);
        Assert.False(view.CredentialConfigured);
    }
}
