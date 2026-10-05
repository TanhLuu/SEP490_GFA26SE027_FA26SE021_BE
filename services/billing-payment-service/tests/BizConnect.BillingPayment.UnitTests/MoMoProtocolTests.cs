using Microsoft.Extensions.Configuration;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Infrastructure.Payments;
using BizConnect.BillingPayment.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class MoMoProtocolTests
{
    private static readonly MoMoDestination Destination = new("FIXTURE", "secret://fixture/momo", new("https://test-payment.momo.vn"),
        new("https://example.invalid/return"), new("https://example.invalid/ipn"));
    /* Named assertion step retained by RiskWorkflows.cs. */
    public void CanonicalHmac_StableUtf8SignatureRejectsModifiedFieldsMissingValuesAndWrongKeys()
    {
        var value = MoMoFixture.Ipn(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        value.OrderInfo = "PhÃƒÂ­ hÃ¡Â»â„¢i viÃƒÂªn"; MoMoFixture.SignIpn(value);
        MoMoProtocol.ValidateIpn(value);
        Assert.True(MoMoProtocol.Matches(value.Signature, MoMoProtocol.IpnInput(MoMoFixture.Access, value), MoMoFixture.Secret));
        var original = value.Signature;
        value.Amount++; Assert.False(MoMoProtocol.Matches(original, MoMoProtocol.IpnInput(MoMoFixture.Access, value), MoMoFixture.Secret));
        value.Amount--; value.ResultCode = 1006;
        Assert.False(MoMoProtocol.Matches(original, MoMoProtocol.IpnInput(MoMoFixture.Access, value), MoMoFixture.Secret));
        value.ResultCode = 0;
        Assert.False(MoMoProtocol.Matches(original, MoMoProtocol.IpnInput(MoMoFixture.Access, value), "wrong-fixture-key"));
        foreach (var invalid in new[] { "", "bad", new string('z', 64) }) Assert.False(MoMoProtocol.Matches(invalid, "text", MoMoFixture.Secret));
        value.Amount = null; Assert.Throws<BillingException>(() => MoMoProtocol.ValidateIpn(value));
        Assert.Equal("f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8",
            MoMoProtocol.Sign("The quick brown fox jumps over the lazy dog", "key"));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task ProductionHttpAdapter_SignsCreateQueryVerifiesCreateResponseAndIpnUsingControlledHttp()
    {
        using var fixture = new MoMoFixture();
        using var http = new HttpClient(fixture);
        var client = new MoMoPaymentClient(http, fixture); var invoice = Guid.NewGuid(); var intent = Guid.NewGuid(); var request = Guid.NewGuid();
        var order = new MoMoOrder(request.ToString("N"), "BP-" + intent.ToString("N"), 500000, "Billing invoice " + invoice.ToString("N"));
        var launched = await client.CreateAsync(Destination, order, default); Assert.Equal(0, launched.ResultCode); Assert.NotNull(launched.PayUrl);
        Assert.Equal(123456789, (await client.QueryAsync(Destination, order, default)).TransId);
        Assert.Equal(0, (await client.VerifyIpnAsync(Destination, order, MoMoFixture.Ipn(invoice, intent, request), default)).ResultCode);
        Assert.Equal(2, fixture.Requests.Count);
        fixture.BadSignature = true;
        Assert.Equal("MOMO_RESPONSE_SIGNATURE_INVALID", (await Assert.ThrowsAsync<BillingException>(() => client.CreateAsync(Destination, order, default))).Code);
        fixture.BadSignature = false; fixture.WrongAmount = true;
        Assert.Equal("MOMO_RESULT_MISMATCH", (await Assert.ThrowsAsync<BillingException>(() => client.QueryAsync(Destination, order, default))).Code);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task ProviderFailure_SanitizesNetworkTimeoutMalformedJsonAndHonorsCancellation()
    {
        using var fixture = new MoMoFixture(); using var http = new HttpClient(fixture); var client = new MoMoPaymentClient(http, fixture);
        var order = new MoMoOrder("request", "order", 500000, "invoice");
        foreach (var (failure, code) in new[] { ("timeout", "MOMO_TIMEOUT"), ("network", "MOMO_UNAVAILABLE"), ("json", "MOMO_RESPONSE_INVALID") })
        {
            fixture.Failure = failure;
            var error = await Assert.ThrowsAsync<BillingException>(() => client.CreateAsync(Destination, order, default));
            Assert.Equal(code, error.Code); Assert.DoesNotContain("fixture-raw-provider-secret", error.ToString());
        }
        fixture.Failure = "timeout"; using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.CreateAsync(Destination, order, cancel.Token));
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task RuntimeConfiguration_RequiresExternalSecretsAndHttpsCallbacksAndRejectsArbitraryProviderEndpoint()
    {
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>()).Build();
        var source = new BizConnect.BillingPayment.Infrastructure.Configuration.MoMoConfigurationSource(config);
        var runtime = new MoMoRuntime(config, source); var resolver = new ConfigurationMoMoSecretResolver(config);
        Assert.Equal("PLATFORM_MOMO_CONFIGURATION_NOT_AVAILABLE",
            (await Assert.ThrowsAsync<BillingException>(() => runtime.PlatformAsync(default))).Code);
        Assert.Equal("MOMO_CREDENTIAL_NOT_CONFIGURED",
            (await Assert.ThrowsAsync<BillingException>(() => resolver.ResolveAsync("unknown-reference", default))).Code);
        Assert.Equal("MOMO_CALLBACK_CONFIGURATION_INVALID",
            (await Assert.ThrowsAsync<BillingException>(() => runtime.DestinationAsync("FIXTURE", "secret://fixture/momo", default))).Code);
        using var fixture = new MoMoFixture(); using var http = new HttpClient(fixture); var client = new MoMoPaymentClient(http, fixture);
        await Assert.ThrowsAsync<BillingException>(() => client.CreateAsync(Destination with { Endpoint = new Uri("https://example.invalid") },
            new("id", "order", 1000, "invoice"), default));
        Assert.Empty(fixture.Requests);
    }

}