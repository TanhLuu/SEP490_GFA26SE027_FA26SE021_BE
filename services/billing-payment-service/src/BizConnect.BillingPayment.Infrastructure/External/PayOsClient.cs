using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace BizConnect.BillingPayment.Infrastructure.External;
/// <summary>
/// PayOS v2 merchant API. Requests authenticate with the merchant client id / API key; signed `data` in responses
/// must be verified with the checksum key. Never logs or returns raw provider bodies.
/// </summary>
public sealed class PayOsClient(HttpClient http, IPayOsSecretResolver resolver) : IPayOsClient
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);
    public async Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct)
    {
        var credential = await Credential(destination, ct);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(destination.Endpoint, "v2/payment-requests"))
        {
            Content = JsonContent.Create(new { orderCode = order.OrderCode, amount = order.Amount, description = order.Description, expiredAt = order.ExpiresAt?.ToUnixTimeSeconds(), items = order.InvoiceNumber is null ? null : new[] { new { name = "Hóa đơn " + order.InvoiceNumber, quantity = 1, price = order.Amount } }, cancelUrl = destination.CancelUrl.AbsoluteUri, returnUrl = destination.ReturnUrl.AbsoluteUri, signature = PayOsProtocol.Sign(PayOsProtocol.CreateInput(destination, order), credential.ChecksumKey) }, options: new JsonSerializerOptions(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull })
        };
        using var response = await Send(request, credential, ct);
        var root = response.RootElement;
        var code = Text(root, "code", 10);
        // A create error is not proof that the order does not exist. Keep its persisted intent
        // for an authoritative query instead of classifying an ambiguous result as a failed charge.
        if (code != "00")
            throw new BillingException(502, "PAYOS_CREATE_NOT_CONFIRMED");
        var data = Data(root, credential);
        if (Long(data, "orderCode") != order.OrderCode || Long(data, "amount") != order.Amount)
            throw new BillingException(502, "PAYOS_RESULT_MISMATCH");
        var checkout = Text(data, "checkoutUrl", 2000);
        if (!Uri.TryCreate(checkout, UriKind.Absolute, out var url) || url.Scheme != "https" || url.UserInfo.Length != 0 || !(url.Host == "payos.vn" || url.Host.EndsWith(".payos.vn", StringComparison.Ordinal)))
            throw new BillingException(502, "PAYOS_PAYMENT_URL_INVALID");
        return new(true, checkout, Details(data), Bank(data));
    }

    public async Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
    {
        var credential = await Credential(destination, ct);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(destination.Endpoint, "v2/payment-requests/" + orderCode.ToString(CultureInfo.InvariantCulture)));
        using var response = await Send(request, credential, ct);
        var code = Text(response.RootElement, "code", 10);
        if (code == "101")
            throw new BillingException(502, "PAYOS_ORDER_NOT_FOUND");
        if (code != "00")
            throw new BillingException(502, "PAYOS_QUERY_FAILED");
        var data = Data(response.RootElement, credential);
        if (Long(data, "orderCode") != orderCode)
            throw new BillingException(502, "PAYOS_RESULT_MISMATCH");
        var details = Details(data);
        var amountPaid = Long(data, "amountPaid");
        var amount = Long(data, "amount");
        if (details.AmountRemaining is { } remaining && remaining != Math.Max(0, amount - amountPaid) && Text(data, "status", 30)is not ("CANCELLED" or "EXPIRED") || details.Transactions.Sum(t => (decimal)t.Amount) > amountPaid)
            throw new BillingException(502, "PAYOS_RESULT_MISMATCH");
        var last = details.Transactions.OrderBy(t => t.OccurredAt).ThenBy(t => t.Reference, StringComparer.Ordinal).LastOrDefault();
        var reference = last?.Reference;
        var paidAt = last?.OccurredAt;
        // The signed provider response supplies the link ID; never accept a checkout
        // destination from callback query parameters or another caller-controlled URL.
        string? checkout = null;
        if (data.TryGetProperty("id", out var link) && link.ValueKind == JsonValueKind.String && link.GetString()is { } id && System.Text.RegularExpressions.Regex.IsMatch(id, "\\A[a-fA-F0-9]{32}\\z"))
            checkout = "https://pay.payos.vn/web/" + id;
        return new(orderCode, Long(data, "amount"), Long(data, "amountPaid"), Text(data, "status", 30), reference, paidAt, checkout, details);
    }

    public async Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
    {
        var credential = await Credential(destination, ct);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(destination.Endpoint, "v2/payment-requests/" + orderCode.ToString(CultureInfo.InvariantCulture) + "/cancel"))
        {
            Content = JsonContent.Create(new { cancellationReason = "Unpaid purchase cancelled" })
        };
        using var response = await Send(request, credential, ct);
        if (Text(response.RootElement, "code", 10) != "00")
            throw new BillingException(502, "PAYOS_CANCELLATION_NOT_CONFIRMED");
        var data = Data(response.RootElement, credential);
        if (Long(data, "orderCode") != orderCode)
            throw new BillingException(502, "PAYOS_RESULT_MISMATCH");
        return await QueryAsync(destination, orderCode, ct);
    }

    public async Task<bool> VerifyWebhookAsync(PayOsDestination destination, JsonElement data, string signature, CancellationToken ct)
    {
        var credential = await Credential(destination, ct);
        return PayOsProtocol.Matches(signature, PayOsProtocol.DataInput(data), credential.ChecksumKey);
    }

    private async Task<PayOsCredentials> Credential(PayOsDestination destination, CancellationToken ct)
    {
        var credential = await resolver.ResolveAsync(destination.SecretReference, ct);
        // The configured reference must belong to the destination merchant it is used for.
        if (credential.ClientId != destination.ClientId)
            throw new BillingException(422, "PAYOS_CREDENTIAL_NOT_CONFIGURED");
        return credential;
    }

    private async Task<JsonDocument> Send(HttpRequestMessage request, PayOsCredentials credential, CancellationToken ct)
    {
        request.Headers.Add("x-client-id", credential.ClientId);
        request.Headers.Add("x-api-key", credential.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new BillingException(502, "PAYOS_HTTP_ERROR");
            var json = await response.Content.ReadAsStringAsync(ct);
            if (json.Length > 65536)
                throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
            var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                document.Dispose();
                throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
            }

            return document;
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BillingException(503, "PAYOS_TIMEOUT");
        }
        catch (HttpRequestException)
        {
            throw new BillingException(502, "PAYOS_UNAVAILABLE");
        }
        catch (JsonException)
        {
            throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        }
    // Never log/copy raw provider response, HttpRequestException text or credentials.
    }

    private static JsonElement Data(JsonElement root, PayOsCredentials credential)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        if (!root.TryGetProperty("signature", out var signature) || signature.ValueKind != JsonValueKind.String || !PayOsProtocol.Matches(signature.GetString(), PayOsProtocol.DataInput(data), credential.ChecksumKey))
            throw new BillingException(502, "PAYOS_RESPONSE_SIGNATURE_INVALID");
        return data;
    }

    // Signed with the rest of `data`; absent fields leave the payout check to the approved account alone.
    private static PayOsBankAccount? Bank(JsonElement data) =>
        OptionalText(data, "bin", 20) is { } bin && OptionalText(data, "accountNumber", 40) is { } number ? new(bin, number, OptionalText(data, "accountName", 200) ?? string.Empty) : null;

    private static PayOsPaymentDetails Details(JsonElement data)
    {
        var transfers = new List<PayOsTransfer>();
        if (data.TryGetProperty("transactions", out var transactions) && transactions.ValueKind != JsonValueKind.Null)
        {
            if (transactions.ValueKind != JsonValueKind.Array)
                throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
            foreach (var transaction in transactions.EnumerateArray())
            {
                var reference = Text(transaction, "reference", 140);
                var amount = Long(transaction, "amount");
                var occurred = OptionalTime(transaction, "transactionDateTime");
                transfers.Add(new(reference, amount, occurred));
            }

            if (transfers.GroupBy(t => t.Reference).Any(g => g.Count() != 1))
                throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        }

        long? remaining = data.TryGetProperty("amountRemaining", out var value) && value.ValueKind != JsonValueKind.Null ? Remaining(value) : null;
        return new(OptionalText(data, "id", 100) ?? OptionalText(data, "paymentLinkId", 100), OptionalText(data, "description", 500), OptionalTime(data, "createdAt"), OptionalTime(data, "canceledAt"), OptionalText(data, "cancellationReason", 2000), remaining, transfers);
    }

    // Nothing remains of an order that received more than its amount, even if PayOS counts below zero.
    private static long Remaining(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? Math.Max(0, number) : throw new BillingException(502, "PAYOS_RESPONSE_INVALID");

    private static string? OptionalText(JsonElement data, string key, int max) => !data.TryGetProperty(key, out var value) || value.ValueKind == JsonValueKind.Null || value.ValueKind == JsonValueKind.String && value.GetString() == "" ? null : Text(data, key, max);
    private static DateTimeOffset? OptionalTime(JsonElement data, string key)
    {
        var value = OptionalText(data, key, 50);
        return value is null ? null : Time(value) ?? throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
    }

    /// <summary>Provider timestamps with an offset, or offset-less timestamps in Vietnam time. Persist UTC.</summary>
    internal static DateTimeOffset? Time(string value)
    {
        if (System.Text.RegularExpressions.Regex.IsMatch(value, @"(?:Z|[+-]\d{2}:\d{2})$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
            return exact.ToUniversalTime();
        return DateTime.TryParseExact(value, ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", "yyyy-MM-dd'T'HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local) ? new DateTimeOffset(local, Vietnam).ToUniversalTime() : null;
    }

    private static string Text(JsonElement root, string key, int max)
    {
        if (!root.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String)
            throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        var text = value.GetString()!;
        if (text.Length == 0 || text.Length > max || text.Any(char.IsControl))
            throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        return text;
    }

    private static long Long(JsonElement root, string key)
    {
        if (!root.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number) || number < 0)
            throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        return number;
    }
}
