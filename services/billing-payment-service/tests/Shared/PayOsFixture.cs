using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Infrastructure.Payments;

namespace BizConnect.BillingPayment.Testing;

/// <summary>One request the fixture received: a link creation or a status query, with the merchant client id.</summary>
public sealed record PayOsFixtureRequest(string Kind, string ClientId, long OrderCode, JsonElement? Body);

// Controlled local HTTP fixture only. No public payment network and no real merchant credentials.
public sealed class PayOsFixture : HttpMessageHandler, IPayOsSecretResolver
{
    public const string Client = "FIXTURE";
    public const string PlatformClient = "PLATFORM";
    public const string PlatformReference = "secret://fixture/platform-payos";
    public const string ApiKey = "fixture-api-key-not-real";
    public const string Checksum = "fixture-checksum-not-real";
    public readonly ConcurrentBag<PayOsFixtureRequest> Requests = [];
    /// <summary>Amounts of links created through the fixture, plus any preset by a test for persisted legacy intents.</summary>
    public readonly ConcurrentDictionary<long, long> Amounts = new();
    private readonly ConcurrentDictionary<long, DateTimeOffset> transferTimes = new();
    public string CreateCode { get; set; } = "00";
    /// <summary>PayOS link status returned by a query: PENDING, PAID, CANCELLED, EXPIRED…</summary>
    public string QueryStatus { get; set; } = "PAID";
    /// <summary>Bank reference of the paid transfer; defaults to one reference per order code.</summary>
    public string? Reference { get; set; }
    public bool WrongAmount { get; set; }
    public bool BadSignature { get; set; }
    public string? Failure { get; set; }

    public Task<PayOsCredentials> ResolveAsync(string reference, CancellationToken ct) =>
        Task.FromResult(new PayOsCredentials(reference == PlatformReference ? PlatformClient : Client, ApiKey, Checksum));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (Failure == "timeout") throw new TaskCanceledException("fixture-raw-provider-secret-must-not-leak");
        if (Failure == "network") throw new HttpRequestException("fixture-raw-provider-secret-must-not-leak");
        if (Failure == "json") return new(HttpStatusCode.OK) { Content = new StringContent("{invalid") };
        if (!request.Headers.TryGetValues("x-api-key", out var keys) || keys.Single() != ApiKey)
            throw new InvalidOperationException("Fixture rejected a request without the merchant API key");
        var client = request.Headers.GetValues("x-client-id").Single();
        if (request.Method == HttpMethod.Post)
        {
            var body = JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(ct));
            var order = body.GetProperty("orderCode").GetInt64(); var amount = body.GetProperty("amount").GetInt64();
            var input = $"amount={amount}&cancelUrl={body.GetProperty("cancelUrl").GetString()}&description={body.GetProperty("description").GetString()}" +
                $"&orderCode={order}&returnUrl={body.GetProperty("returnUrl").GetString()}";
            if (body.GetProperty("signature").GetString() != PayOsProtocol.Sign(input, Checksum))
                throw new InvalidOperationException("Fixture rejected invalid official request HMAC");
            Requests.Add(new("create", client, order, body.Clone())); Amounts[order] = amount;
            return Response(CreateCode, new { orderCode = order, amount, checkoutUrl = "https://pay.payos.vn/web/fixture", status = "PENDING" });
        }
        var orderCode = long.Parse(request.RequestUri!.AbsolutePath.Split('/').Last(), CultureInfo.InvariantCulture);
        Requests.Add(new("query", client, orderCode, null));
        if (Interlocked.Exchange(ref barrier, null) is { } wait) await wait();
        var expected = Amounts.TryGetValue(orderCode, out var known) ? known : 500000;
        var reported = WrongAmount ? expected + 1 : expected;
        var paid = QueryStatus == "PAID";
        var transactions = paid
            ? new object[] { new { reference = Reference ?? "FT" + orderCode.ToString(CultureInfo.InvariantCulture), amount = reported,
                transactionDateTime = transferTimes.GetOrAdd(orderCode, _ => DateTimeOffset.UtcNow).ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) } }
            : [];
        return Response("00", new { orderCode, amount = reported, amountPaid = paid ? reported : 0, status = QueryStatus, transactions });
    }
    private Func<Task>? barrier;
    /// <summary>Runs once, inside the next status query (then clears itself).</summary>
    public void ArmQueryBarrier(Func<Task> wait) => barrier = wait;

    private HttpResponseMessage Response(string code, object data)
    {
        var element = JsonSerializer.SerializeToElement(data);
        var signature = BadSignature ? new string('0', 64) : PayOsProtocol.Sign(PayOsProtocol.DataInput(element), Checksum);
        var text = JsonSerializer.Serialize(new { code, desc = code == "00" ? "success" : "fixture failure", data = element, signature });
        return new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
    }

    /// <summary>A PayOS webhook body for an order, signed with the fixture checksum key (or tampered after signing).</summary>
    public static Dictionary<string, object?> Webhook(long orderCode, long amount = 500000, bool tamper = false)
    {
        var data = JsonSerializer.SerializeToElement(new
        {
            orderCode, amount, description = "BC FIXTURE", accountNumber = "0000000000",
            reference = "FT" + orderCode.ToString(CultureInfo.InvariantCulture), transactionDateTime = "2026-10-14 10:00:00",
            currency = "VND", paymentLinkId = "fixture-link", code = "00", desc = "success"
        });
        var signature = PayOsProtocol.Sign(PayOsProtocol.DataInput(data), Checksum);
        if (tamper) data = JsonSerializer.SerializeToElement(new { orderCode, amount = amount + 1 });
        return new() { ["code"] = "00", ["desc"] = "success", ["success"] = true, ["data"] = data, ["signature"] = signature };
    }
}
