using System.Net;
using System.Text;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Payments;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class MerchantConnectionProbeTests
{
    private static readonly MerchantSecrets Keys = new() { ApiKey = "test-api", ChecksumKey = "test-checksum" };
    private static MerchantConnectionProbe Probe(Handler handler, string? endpoint = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["PayOS:BaseUrl"] = endpoint ?? "https://api-merchant.payos.vn/"
        }).Build();
        return new(new HttpClient(handler) { MaxResponseContentBufferSize = 65536 }, config);
    }
    [Fact]
    public async Task PayOs_MissingLinkIsReadOnlyAndDoesNotClaimChecksumVerification()
    {
        var handler = new Handler(r => {
            Assert.Equal(HttpMethod.Get, r.Method);
            Assert.StartsWith("https://api-merchant.payos.vn/v2/payment-requests/", r.RequestUri!.AbsoluteUri);
            Assert.True(Guid.TryParseExact(r.RequestUri.Segments.Last(), "N", out _));
            Assert.Equal("merchant", r.Headers.GetValues("x-client-id").Single());
            Assert.Equal(Keys.ApiKey, r.Headers.GetValues("x-api-key").Single());
            Assert.Null(r.Content);
            return Task.FromResult(Json(new { code = "231", data = (object?)null }));
        });
        Assert.False(await Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default));
        Assert.Equal(1, handler.Calls);
    }
    [Theory]
    [InlineData("Mã thanh toán không tồn tại")]
    [InlineData("Payment link not found")]
    public async Task PayOs_LiveMissingLinkCode101IsReachableButNotCredentialVerification(string description)
    {
        var handler = new Handler(_ => Task.FromResult(Json(new { code = "101", desc = description, data = (object?)null })));
        Assert.False(await Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default));
        Assert.Equal(1, handler.Calls);
    }
    [Theory]
    [InlineData("Kênh thanh toán không tồn tại")]
    [InlineData("Invalid API key")]
    [InlineData(null)]
    public async Task PayOs_Other101ErrorsAreNotAccepted(string? description)
    {
        var handler = new Handler(_ => Task.FromResult(Json(new { code = "101", desc = description })));
        Assert.Equal("MERCHANT_TEST_REJECTED", (await Assert.ThrowsAsync<BillingException>(() =>
            Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default))).Code);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PayOs_SignedResultVerifiesChecksumOrRejectsWrongKey(bool invalid)
    {
        var handler = new Handler(r => {
            var data = JsonSerializer.SerializeToElement(new { id = r.RequestUri!.Segments.Last(), orderCode = 1 });
            var signature = PayOsProtocol.Sign(PayOsProtocol.DataInput(data), invalid ? "wrong-key" : Keys.ChecksumKey!);
            return Task.FromResult(Json(new { code = "00", data, signature }));
        });
        if (invalid) Assert.Equal("MERCHANT_TEST_SIGNATURE_INVALID", (await Assert.ThrowsAsync<BillingException>(() => Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default))).Code);
        else Assert.True(await Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default));
    }
    [Theory]
    [InlineData(401, "MERCHANT_TEST_AUTHENTICATION_FAILED")]
    [InlineData(403, "MERCHANT_TEST_AUTHENTICATION_FAILED")]
    [InlineData(429, "MERCHANT_TEST_RATE_LIMITED")]
    [InlineData(500, "MERCHANT_TEST_UNAVAILABLE")]
    [InlineData(302, "MERCHANT_TEST_UNAVAILABLE")]
    public async Task HttpFailuresReturnSafeCodesOnly(int status, string expected)
    {
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) {
            Content = new StringContent("sensitive-provider-detail") }));
        var error = await Assert.ThrowsAsync<BillingException>(() => Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default));
        Assert.Equal(expected, error.Code); Assert.DoesNotContain("sensitive", error.Message);
    }
    [Theory]
    [InlineData("{\"code\":\"00\",\"code\":\"231\"}")]
    [InlineData("not-json")]
    [InlineData("{\"code\":\"00\"}")]
    public async Task MalformedResponseNeverPasses(string body)
    {
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }));
        Assert.Equal("MERCHANT_TEST_RESPONSE_INVALID", (await Assert.ThrowsAsync<BillingException>(() => Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default))).Code);
    }
    [Fact]
    public async Task UnknownProviderCodeDoesNotPass()
    {
        var handler = new Handler(_ => Task.FromResult(Json(new { code = "unexpected" })));
        Assert.Equal("MERCHANT_TEST_REJECTED", (await Assert.ThrowsAsync<BillingException>(() => Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default))).Code);
    }
    [Fact]
    public async Task TimeoutIsSafeAndCallerCancellationPropagates()
    {
        var handler = new Handler(_ => throw new TaskCanceledException("sensitive"));
        Assert.Equal("MERCHANT_TEST_TIMEOUT", (await Assert.ThrowsAsync<BillingException>(() => Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default))).Code);
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Probe(handler).TestAsync(PaymentProvider.PAYOS, "merchant", Keys, cancellation.Token));
    }
    [Fact]
    public async Task InvalidEndpointIsRejectedBeforeSendingKeys()
    {
        var handler = new Handler(_ => throw new InvalidOperationException());
        Assert.Equal("PAYOS_ENDPOINT_INVALID", (await Assert.ThrowsAsync<BillingException>(() => Probe(handler, "http://api-merchant.payos.vn/").TestAsync(PaymentProvider.PAYOS, "merchant", Keys, default))).Code);
        Assert.Equal(0, handler.Calls);
    }
    private static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK) {
        Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { ct.ThrowIfCancellationRequested(); Calls++; return respond(request); }
    }
}
