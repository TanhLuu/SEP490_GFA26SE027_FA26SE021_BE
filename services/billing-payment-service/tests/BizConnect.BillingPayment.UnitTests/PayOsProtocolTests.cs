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
