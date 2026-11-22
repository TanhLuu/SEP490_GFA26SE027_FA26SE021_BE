using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BizConnect.BillingPayment.IntegrationTests.Fixtures;

public sealed record TestWebhook(JsonElement Data, string Signature);

/// <summary>Protocol fixtures sign explicit canonical strings, independently of PayOsProtocol.</summary>
public static class TestPayOsPayloads
{
    public static TestWebhook Webhook(long orderCode, long amount, string reference)
    {
        var data = JsonSerializer.SerializeToElement(new
        {
            orderCode, amount, description = "Integration payment", accountNumber = "1234567890",
            reference, transactionDateTime = "2026-11-21 20:00:00", currency = "VND",
            paymentLinkId = "0123456789abcdef0123456789abcdef", code = "00", desc = "success"
        });
        var input = FormattableString.Invariant($"accountNumber=1234567890&amount={amount}&code=00&currency=VND&desc=success&description=Integration payment&orderCode={orderCode}&paymentLinkId=0123456789abcdef0123456789abcdef&reference={reference}&transactionDateTime=2026-11-21 20:00:00");
        return new(data, Sign(input));
    }

    public static string Sign(string canonical) => Convert.ToHexString(HMACSHA256.HashData(
        Encoding.UTF8.GetBytes(TestPayOsSecretResolver.DefaultChecksumKey), Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
}

/// <summary>Only provider HTTP is fake; the production PayOsClient parses and verifies every response.</summary>
public sealed class TestPayOsHandler : HttpMessageHandler
{
    private sealed record Payment(long Amount, long Paid, string Reference, DateTimeOffset OccurredAt);
    private readonly ConcurrentDictionary<long, Payment> payments = new();
    private readonly TaskCompletionSource queryGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int requiredQueries, arrivedQueries, requestCount;
    public int RequestCount => Volatile.Read(ref requestCount);
    public bool InvalidResponseSignature { get; set; }

    public void Paid(long orderCode, long amount, string reference, DateTimeOffset occurredAt) =>
        payments[orderCode] = new(amount, amount, reference, occurredAt);

    public void RequireConcurrentQueries(int count) => requiredQueries = count;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Interlocked.Increment(ref requestCount);
        if (request.Method != HttpMethod.Get || request.RequestUri?.Host != "api-merchant.payos.vn"
            || !long.TryParse(request.RequestUri.Segments.Last(), out var orderCode)
            || !payments.TryGetValue(orderCode, out var payment))
            throw new InvalidOperationException("Unexpected provider request in integration test.");
        if (requiredQueries > 0)
        {
            if (Interlocked.Increment(ref arrivedQueries) >= requiredQueries) queryGate.TrySetResult();
            await queryGate.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
        }

        var time = payment.OccurredAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        const string linkId = "0123456789abcdef0123456789abcdef";
        var transfers = new[] { new { amount = payment.Paid, reference = payment.Reference, transactionDateTime = time } };
        var data = new
        {
            id = linkId, orderCode, amount = payment.Amount, amountPaid = payment.Paid,
            amountRemaining = payment.Amount - payment.Paid, status = "PAID",
            description = "Integration payment", createdAt = time, transactions = transfers
        };
        // Explicit expected PayOS field order, without calling production canonicalization.
        var transferJson = JsonSerializer.Serialize(transfers);
        var canonical = FormattableString.Invariant($"amount={payment.Amount}&amountPaid={payment.Paid}&amountRemaining={payment.Amount - payment.Paid}&createdAt={time}&description=Integration payment&id={linkId}&orderCode={orderCode}&status=PAID&transactions={transferJson}");
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                code = "00", desc = "success", data,
                signature = InvalidResponseSignature ? new string('0', 64) : TestPayOsPayloads.Sign(canonical)
            })
        };
    }
}
