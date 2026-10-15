using System.Net;
using System.Text;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Payments;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class PayOsWebhookRegistrarTests
{
    private const string Webhook = "https://bizconnect.example/billing-payment/api/billing/payos/webhook";
    private static readonly MerchantSecrets Keys = new() { ApiKey = "api-key", ChecksumKey = "checksum-key" };

    private static PayOsWebhookRegistrar Registrar(Handler handler, string? webhook = Webhook) =>
        new(new HttpClient(handler), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["PayOS:WebhookUrl"] = webhook }).Build());

    [Fact]
    public async Task ConfirmsTheConfiguredUrlWithTheMerchantKeys()
    {
        var handler = new Handler("""{"code":"00","desc":"success","data":{}}""");
        Assert.Equal(WebhookRegistration.Registered, await Registrar(handler).RegisterAsync(PaymentProvider.PAYOS, "client-1", Keys, default));
        var request = handler.Requests.Single();
        Assert.Equal("https://api-merchant.payos.vn/confirm-webhook", request.RequestUri!.AbsoluteUri);
        Assert.Equal("client-1", request.Headers.GetValues("x-client-id").Single());
        Assert.Equal("api-key", request.Headers.GetValues("x-api-key").Single());
        Assert.Equal($$"""{"webhookUrl":"{{Webhook}}"}""", handler.Bodies.Single());
    }

    [Theory]
    [InlineData(null, WebhookRegistration.NotConfigured)]
    [InlineData("", WebhookRegistration.NotConfigured)]
    [InlineData("http://bizconnect.example/billing-payment/api/billing/payos/webhook", WebhookRegistration.InvalidUrl)]
    [InlineData("https://localhost/billing-payment/api/billing/payos/webhook", WebhookRegistration.InvalidUrl)]
    [InlineData("https://user:pass@bizconnect.example/webhook", WebhookRegistration.InvalidUrl)]
    public async Task NothingIsSentWithoutAPublicHttpsUrl(string? webhook, string expected)
    {
        var handler = new Handler("""{"code":"00"}""");
        Assert.Equal(expected, await Registrar(handler, webhook).RegisterAsync(PaymentProvider.PAYOS, "client-1", Keys, default));
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("""{"code":"20","desc":"Webhook url invalid"}""", HttpStatusCode.OK, WebhookRegistration.Rejected)]
    [InlineData("""{"code":"00"}""", HttpStatusCode.Unauthorized, WebhookRegistration.Rejected)]
    [InlineData("{invalid", HttpStatusCode.OK, WebhookRegistration.Unavailable)]
    public async Task ProviderFailuresAreReportedNotThrown(string body, HttpStatusCode status, string expected) =>
        Assert.Equal(expected, await Registrar(new Handler(body, status)).RegisterAsync(PaymentProvider.PAYOS, "client-1", Keys, default));

    [Fact]
    public async Task NetworkFailureIsReportedNotThrown() =>
        Assert.Equal(WebhookRegistration.Unavailable,
            await Registrar(new Handler(null)).RegisterAsync(PaymentProvider.PAYOS, "client-1", Keys, default));

    private sealed class Handler(string? body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public List<string> Bodies { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct));
            if (body is null) throw new HttpRequestException("fixture network failure");
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
