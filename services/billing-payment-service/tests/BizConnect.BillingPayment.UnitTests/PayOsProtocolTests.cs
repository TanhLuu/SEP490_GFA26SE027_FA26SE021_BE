using System.Net;
using System.Text;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Payments;
using Xunit;
using Microsoft.Extensions.Configuration;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class PayOsProtocolTests
{
    private const string Key = "checksum-key-for-tests";
    private static readonly PayOsDestination Destination = new("client-1", "secret://payos/client-1",
        new Uri("https://api-merchant.payos.vn/"), new Uri("https://web.example/return"), new Uri("https://web.example/cancel"));
    private static readonly PayOsOrder Order = new(123456, 2000, "BC0123456789AB");

    // Expected HMACs computed independently with `openssl dgst -sha256 -hmac`.
    [Fact]
    public void CreateSignatureMatchesTheDocumentedCanonicalInput()
    {
        var input = PayOsProtocol.CreateInput(Destination, Order);
        Assert.Equal("amount=2000&cancelUrl=https://web.example/cancel&description=BC0123456789AB&orderCode=123456&returnUrl=https://web.example/return", input);
        Assert.Equal("c6ab7f3efe0852ae202166dc1eee5c8a17281d2d68a7f6a98a0dd928ea85525b", PayOsProtocol.Sign(input, Key));
    }

    [Fact]
    public void WebhookDataIsSortedByKeyAndNullsAreEmpty()
    {
        using var data = JsonDocument.Parse("""
            {"orderCode":123456,"amount":2000,"description":"BC0123456789AB","accountNumber":"12345678","reference":"FT123",
             "transactionDateTime":"2026-10-13 15:30:00","code":"00","virtualAccountName":null}
            """);
        var input = PayOsProtocol.DataInput(data.RootElement);
        Assert.Equal("accountNumber=12345678&amount=2000&code=00&description=BC0123456789AB&orderCode=123456&reference=FT123&transactionDateTime=2026-10-13 15:30:00&virtualAccountName=", input);
        Assert.True(PayOsProtocol.Matches("501aac12fa567d4b231e692ee68fe287bc242b9c588d5f0324f49fa926f84575", input, Key));
        Assert.True(PayOsProtocol.Matches("501AAC12FA567D4B231E692EE68FE287BC242B9C588D5F0324F49FA926F84575", input, Key));
        Assert.False(PayOsProtocol.Matches("501aac12fa567d4b231e692ee68fe287bc242b9c588d5f0324f49fa926f84576", input, Key));
        Assert.False(PayOsProtocol.Matches(null, input, Key));
    }

    [Theory]
    [InlineData("PAID", 2000, PaymentOutcome.Succeeded)]
    [InlineData("PAID", 1000, PaymentOutcome.Pending)]
    [InlineData("UNDERPAID", 1000, PaymentOutcome.Pending)]
    [InlineData("PENDING", 0, PaymentOutcome.Pending)]
    [InlineData("CANCELLED", 0, PaymentOutcome.Failed)]
    [InlineData("EXPIRED", 0, PaymentOutcome.Failed)]
    [InlineData("SOMETHING_NEW", 0, PaymentOutcome.Unknown)]
    public void PaymentStatesMapToOutcomes(string status, long paid, PaymentOutcome outcome)
    {
        var result = VerifiedPayment.FromPayOs("client-1", new PayOsPaymentState(123456, 2000, paid, status, "FT123", DateTimeOffset.UtcNow));
        Assert.Equal(outcome, result.Outcome);
        Assert.Equal(PaymentProvider.PAYOS, result.Provider);
        Assert.Equal("123456", result.OrderId);
        Assert.Equal("PAYOS-FT123", result.TransactionId);
        Assert.True(result.RequestVerified);
    }

    [Fact]
    public async Task ClientCreatesALinkVerifiesSignedDataAndReadsTheAuthoritativeState()
    {
        var handler = new Handler();
        var client = new PayOsClient(new HttpClient(handler), new Credentials());
        var created = await client.CreateAsync(Destination, Order, CancellationToken.None);
        Assert.True(created.Accepted);
        Assert.Equal("https://pay.payos.vn/web/abc", created.CheckoutUrl);
        Assert.Equal("client-1", handler.Requests[0].Headers.GetValues("x-client-id").Single());
        Assert.Contains("\"signature\":\"c6ab7f3efe0852ae202166dc1eee5c8a17281d2d68a7f6a98a0dd928ea85525b\"", handler.Bodies[0]);

        var state = await client.QueryAsync(Destination, 123456, CancellationToken.None);
        Assert.Equal(("PAID", 2000L, "FT123"), (state.Status, state.AmountPaid, state.Reference));
        Assert.Equal(new DateTimeOffset(2026, 10, 13, 15, 30, 0, TimeSpan.FromHours(7)), state.PaidAt);

        handler.TamperSignature = true;
        var error = await Assert.ThrowsAsync<BillingException>(() => client.QueryAsync(Destination, 123456, CancellationToken.None));
        Assert.Equal("PAYOS_RESPONSE_SIGNATURE_INVALID", error.Code);
    }

    [Theory]
    [InlineData("101", "PAYOS_ORDER_NOT_FOUND")]
    [InlineData("20", "PAYOS_QUERY_FAILED")]
    public async Task QueryDistinguishesMissingOrdersFromOtherProviderErrors(string code, string expected)
    {
        var handler = new Handler { ResponseCode = code };
        var client = new PayOsClient(new HttpClient(handler), new Credentials());
        var error = await Assert.ThrowsAsync<BillingException>(() => client.QueryAsync(Destination, Order.OrderCode, default));
        Assert.Equal(expected, error.Code);
    }

    [Fact]
    public async Task CancellationUsesDocumentedPostAndRequeriesTheSignedState()
    {
        var handler = new Handler(); var client = new PayOsClient(new HttpClient(handler), new Credentials());
        var result = await client.CancelAsync(Destination, Order.OrderCode, default);
        Assert.Equal("CANCELLED", result.Status); Assert.Equal(0, result.AmountPaid);
        Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
        Assert.Equal("/v2/payment-requests/123456/cancel", handler.Requests[0].RequestUri!.AbsolutePath);
        Assert.Contains("cancellationReason", handler.Bodies[0]);
        Assert.Equal(HttpMethod.Get, handler.Requests[1].Method);
        Assert.Equal("/v2/payment-requests/123456", handler.Requests[1].RequestUri!.AbsolutePath);
        handler.TamperSignature = true;
        var error = await Assert.ThrowsAsync<BillingException>(() => client.CancelAsync(Destination, Order.OrderCode, default));
        Assert.Equal("PAYOS_RESPONSE_SIGNATURE_INVALID", error.Code);
    }

    [Fact]
    public async Task CredentialsOfAnotherMerchantAreRefused()
    {
        var client = new PayOsClient(new HttpClient(new Handler()), new Credentials("someone-else"));
        var error = await Assert.ThrowsAsync<BillingException>(() => client.CreateAsync(Destination, Order, CancellationToken.None));
        Assert.Equal("PAYOS_CREDENTIAL_NOT_CONFIGURED", error.Code);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("null")]
    [InlineData("empty")]
    public async Task UnsignedResponsesCannotConfirmAPayment(string signatureMode)
    {
        var client = new PayOsClient(new HttpClient(new Handler { SignatureMode = signatureMode }), new Credentials());
        var error = await Assert.ThrowsAsync<BillingException>(() => client.QueryAsync(Destination, 123456, default));
        Assert.Equal("PAYOS_RESPONSE_SIGNATURE_INVALID", error.Code);
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public async Task HttpBrowserCallbacksAreDevelopmentOnly(string environment, bool allowed)
    {
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["PayOS:ReturnUrl"] = "http://localhost:5173/payment/return",
            ["PayOS:CancelUrl"] = "http://localhost:5173/payment/cancel"
        }).Build();
        var runtime = new PayOsRuntime(config, new Host(environment));
        if (allowed) Assert.Equal("http", (await runtime.DestinationAsync("client-1", "secret://payos/client-1", default)).ReturnUrl.Scheme);
        else Assert.Equal("PAYOS_CALLBACK_CONFIGURATION_INVALID", (await Assert.ThrowsAsync<BillingException>(() => runtime.DestinationAsync("client-1", "secret://payos/client-1", default))).Code);
    }
    [Theory]
    [InlineData("http://abc.localhost:5173", true)]
    [InlineData("http://localhost:5173", true)]
    [InlineData("http://abc.localhost:9999", false)]
    [InlineData("http://abc.localhost.attacker.test:5173", false)]
    [InlineData("http://a.b.localhost:5173", false)]
    [InlineData("http://abc.localhost:5173/other-path", false)]
    [InlineData("http://user@abc.localhost:5173", false)]
    public async Task BrowserOriginIsRestrictedAndCallbackPathIsServerOwned(string origin, bool allowed)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["PayOS:ReturnUrl"] = "http://localhost:5173/payment/return",
            ["PayOS:CancelUrl"] = "http://localhost:5173/payment/cancel",
            ["PayOS:TenantBaseDomains:0"] = "localhost"
        }).Build();
        var runtime = new PayOsRuntime(config, new Host("Development"));
        var destination = await runtime.DestinationAsync("client-1", "secret://payos/client-1", default);
        if (!allowed) { Assert.Throws<BillingException>(() => runtime.ForBrowser(destination, origin)); return; }
        var browser = runtime.ForBrowser(destination, origin);
        Assert.Equal(new Uri(origin).Host, browser.ReturnUrl.Host);
        Assert.Equal("/payment/return", browser.ReturnUrl.AbsolutePath);
        Assert.Equal("/payment/cancel", browser.CancelUrl.AbsolutePath);
    }
    [Fact]
    public async Task InvoiceNumberAndDeadlineAreSentUnchangedToPayOs()
    {
        var handler = new Handler(); var client = new PayOsClient(new HttpClient(handler), new Credentials());
        var deadline = DateTimeOffset.UtcNow.AddDays(1);
        await client.CreateAsync(Destination, Order with { InvoiceNumber = "INV-20261018-full-invoice-number", ExpiresAt = deadline }, default);
        using var request = JsonDocument.Parse(handler.Bodies[0]);
        Assert.Equal(deadline.ToUnixTimeSeconds(), request.RootElement.GetProperty("expiredAt").GetInt64());
        var item = request.RootElement.GetProperty("items")[0];
        Assert.Equal("Hóa đơn INV-20261018-full-invoice-number", item.GetProperty("name").GetString());
        Assert.Equal(Order.Amount, item.GetProperty("price").GetInt64());
    }
    [Fact]
    public async Task LastTransferTimeAndAllBankReferencesComeFromTheSignedResponse()
    {
        var handler = new Handler { QueryData = """{"id":"abcdefabcdefabcdefabcdefabcdefab","createdAt":"2026-10-13T08:00:00Z","orderCode":123456,"amount":2000,"amountPaid":2000,"amountRemaining":0,"status":"PAID","transactions":[{"reference":"LAST","amount":1300,"transactionDateTime":"2026-10-13 15:30:00"},{"reference":"FIRST","amount":700,"transactionDateTime":"2026-10-13T15:15:00+07:00"}]}""" };
        var state = await new PayOsClient(new HttpClient(handler), new Credentials()).QueryAsync(Destination, 123456, default);
        Assert.Equal("LAST", state.Reference); Assert.Equal(new DateTimeOffset(2026,10,13,8,30,0,TimeSpan.Zero), state.PaidAt);
        Assert.Equal(new DateTimeOffset(2026,10,13,8,0,0,TimeSpan.Zero), state.Details!.CreatedAt);
        Assert.Equal(2, state.Details.Transactions.Count);
    }
    [Fact]
    public async Task ProviderMoneyCannotBeHiddenByAnInconsistentZeroBalance()
    {
        var handler = new Handler { QueryData = """{"orderCode":123456,"amount":2000,"amountPaid":0,"status":"CANCELLED","transactions":[{"reference":"BANK","amount":1000,"transactionDateTime":"2026-10-13 15:30:00"}]}""" };
        var error = await Assert.ThrowsAsync<BillingException>(() => new PayOsClient(new HttpClient(handler), new Credentials()).QueryAsync(Destination, 123456, default));
        Assert.Equal("PAYOS_RESULT_MISMATCH", error.Code);
    }
    [Fact]
    public async Task PaidResponseWithoutTransferTimeCannotInventPaymentTime()
    {
        var handler = new Handler { QueryData = """{"orderCode":123456,"amount":2000,"amountPaid":2000,"status":"PAID","transactions":[{"reference":"BANK","amount":2000}]}""" };
        var state = await new PayOsClient(new HttpClient(handler), new Credentials()).QueryAsync(Destination, 123456, default);
        Assert.Equal(2000, state.AmountPaid); Assert.Null(state.PaidAt);
        Assert.Equal(PaymentOutcome.Pending, VerifiedPayment.FromPayOs("client-1", state).Outcome);
    }
    private sealed class Host(string name) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private sealed class Credentials(string client = "client-1") : IPayOsSecretResolver
    {
        public Task<PayOsCredentials> ResolveAsync(string reference, CancellationToken ct) =>
            Task.FromResult(new PayOsCredentials(client, "api-key", Key));
    }

    private sealed class Handler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public List<string> Bodies { get; } = [];
        public bool TamperSignature { get; set; }
        public string SignatureMode { get; set; } = "valid";
        public string? QueryData { get; set; }
        public string ResponseCode { get; set; } = "00";
        private bool cancelled;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct));
            if (request.RequestUri!.AbsolutePath.EndsWith("/cancel", StringComparison.Ordinal)) cancelled = true;
            var data = cancelled ? """{"orderCode":123456,"amount":2000,"amountPaid":0,"status":"CANCELLED","transactions":[]}"""
                : request.Method == HttpMethod.Post
                ? """{"orderCode":123456,"amount":2000,"checkoutUrl":"https://pay.payos.vn/web/abc","status":"PENDING"}"""
                : QueryData ?? """{"orderCode":123456,"amount":2000,"amountPaid":2000,"status":"PAID","transactions":[{"reference":"FT123","amount":2000,"transactionDateTime":"2026-10-13 15:30:00"}]}""";
            using var parsed = JsonDocument.Parse(data);
            var signature = PayOsProtocol.Sign(PayOsProtocol.DataInput(parsed.RootElement), Key);
            if (TamperSignature) signature = new string('0', 64);
            var signatureProperty = SignatureMode switch {
                "missing" => "", "null" => ",\"signature\":null", "empty" => ",\"signature\":\"\"",
                _ => ",\"signature\":\"" + signature + "\""
            };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""{"code":"{{ResponseCode}}","desc":"success","data":{{data}}{{signatureProperty}}}""", Encoding.UTF8, "application/json")
            };
        }
    }
}
