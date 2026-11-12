using System.Net;
using System.Text;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using PayOsAccountProbe = BizConnect.BillingPayment.Infrastructure.External.PayOsAccountProbe;
using PayOsProtocol = BizConnect.BillingPayment.Infrastructure.External.PayOsProtocol;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.PayoutAccounts;

// Regression tests (not Report 5 cases): reading the bank account PayOS pays out to.
public sealed class PayOsAccountProbeTests
{
    private const string Checksum = "checksum-key";
    private static readonly MerchantSecrets Keys = new() { ApiKey = "api-key", ChecksumKey = Checksum };

    /// <summary>Answers the create call with <paramref name="create"/> and records every request (create, then cancel).</summary>
    private sealed class Provider(Func<HttpRequestMessage, HttpResponseMessage> create, bool cancelFails = false) : HttpMessageHandler
    {
        public readonly List<string> Paths = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            if (request.RequestUri.AbsolutePath.EndsWith("/cancel", StringComparison.Ordinal))
                return cancelFails ? throw new HttpRequestException("down") : Task.FromResult(Json(new { code = "00", desc = "success", data = new { } }));
            return Task.FromResult(create(request));
        }
    }

    private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    /// <summary>Signed like PayOS: every field of `data`, sorted, joined as key=value with '&amp;'.</summary>
    private static HttpResponseMessage Signed(Dictionary<string, object> data, string key = Checksum)
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(data));
        return Json(new { code = "00", desc = "success", data, signature = PayOsProtocol.Sign(PayOsProtocol.DataInput(document.RootElement), key) });
    }

    private static Dictionary<string, object> Link(bool withBank = true)
    {
        var data = new Dictionary<string, object> { ["amount"] = 2000, ["orderCode"] = 1, ["status"] = "PENDING", ["checkoutUrl"] = "https://pay.payos.vn/web/x" };
        if (withBank)
        {
            data["bin"] = "970436";
            data["accountNumber"] = "0123456789";
            data["accountName"] = "HIEP HOI DOANH NGHIEP";
        }
        return data;
    }

    private static Task<PayOsBankAccount> Probe(Provider provider) =>
        new PayOsAccountProbe(new HttpClient(provider), new PayOsRuntime()).ProbeAsync("MERCHANT-T1", Keys, default);

    [Fact]
    public async Task ReadsSignedBankAccountAndCancels()
    {
        var provider = new Provider(_ => Signed(Link()));

        var bank = await Probe(provider);

        Assert.Equal(new PayOsBankAccount("970436", "0123456789", "HIEP HOI DOANH NGHIEP"), bank);
        Assert.Equal("/v2/payment-requests", provider.Paths[0]);
        Assert.EndsWith("/cancel", provider.Paths[1]);
    }

    [Fact]
    public Task RefusedKeys() =>
        Expect.Failure(() => Probe(new Provider(_ => Json(new { code = "201", desc = "Invalid client" }))), "PAYOS_CREDENTIAL_REJECTED");

    [Fact]
    public Task WrongChecksumKey() =>
        Expect.Failure(() => Probe(new Provider(_ => Signed(Link(), "other-key"))), "PAYOS_CHECKSUM_KEY_REJECTED");

    [Fact]
    public Task MissingBankAccount() =>
        Expect.Failure(() => Probe(new Provider(_ => Signed(Link(withBank: false)))), "PAYOS_BANK_ACCOUNT_UNKNOWN");

    [Fact]
    public async Task CancelFailureDoesNotHideAccount()
    {
        var bank = await Probe(new Provider(_ => Signed(Link()), cancelFails: true));
        Assert.Equal("0123456789", bank.AccountNumber);
    }
}
