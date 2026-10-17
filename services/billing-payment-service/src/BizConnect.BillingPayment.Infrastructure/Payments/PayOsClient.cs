using BizConnect.BillingPayment.Application.Configuration;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Payments;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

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
            Content = JsonContent.Create(new
            {
                orderCode = order.OrderCode, amount = order.Amount, description = order.Description,
                expiredAt = order.ExpiresAt?.ToUnixTimeSeconds(),
                cancelUrl = destination.CancelUrl.AbsoluteUri, returnUrl = destination.ReturnUrl.AbsoluteUri,
                signature = PayOsProtocol.Sign(PayOsProtocol.CreateInput(destination, order), credential.ChecksumKey)
            }, options: new JsonSerializerOptions(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull })
        };
        using var response = await Send(request, credential, ct);
        var root = response.RootElement;
        var code = Text(root, "code", 10);
        // A create error is not proof that the order does not exist. Keep its persisted intent
        // for an authoritative query instead of classifying an ambiguous result as a failed charge.
        if (code != "00") throw new BillingException(502, "PAYOS_CREATE_NOT_CONFIRMED");
        var data = Data(root, credential);
        if (Long(data, "orderCode") != order.OrderCode || Long(data, "amount") != order.Amount)
            throw new BillingException(502, "PAYOS_RESULT_MISMATCH");
        var checkout = Text(data, "checkoutUrl", 2000);
        if (!Uri.TryCreate(checkout, UriKind.Absolute, out var url) || url.Scheme != "https" || url.UserInfo.Length != 0 ||
            !(url.Host == "payos.vn" || url.Host.EndsWith(".payos.vn", StringComparison.Ordinal)))
            throw new BillingException(502, "PAYOS_PAYMENT_URL_INVALID");
        return new(true, checkout);
    }

    public async Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
    {
        var credential = await Credential(destination, ct);
        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(destination.Endpoint, "v2/payment-requests/" + orderCode.ToString(CultureInfo.InvariantCulture)));
        using var response = await Send(request, credential, ct);
        if (Text(response.RootElement, "code", 10) != "00") throw new BillingException(502, "PAYOS_QUERY_FAILED");
        var data = Data(response.RootElement, credential);
        if (Long(data, "orderCode") != orderCode) throw new BillingException(502, "PAYOS_RESULT_MISMATCH");
        string? reference = null; DateTimeOffset? paidAt = null;
        if (data.TryGetProperty("transactions", out var transactions) && transactions.ValueKind == JsonValueKind.Array)
        {
            foreach (var transaction in transactions.EnumerateArray())
            {
                if (transaction.ValueKind != JsonValueKind.Object || !transaction.TryGetProperty("reference", out var r) ||
                    r.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(r.GetString())) continue;
                reference = r.GetString()!;
                if (reference.Length > 140 || reference.Any(char.IsControl)) throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
                paidAt = transaction.TryGetProperty("transactionDateTime", out var t) && t.ValueKind == JsonValueKind.String ? Time(t.GetString()!) : null;
                break;
            }
        }
        // The signed provider response supplies the link ID; never accept a checkout
        // destination from callback query parameters or another caller-controlled URL.
        string? checkout = null;
        if (data.TryGetProperty("id", out var link) && link.ValueKind == JsonValueKind.String &&
            link.GetString() is { } id && System.Text.RegularExpressions.Regex.IsMatch(id, "\\A[a-fA-F0-9]{32}\\z"))
            checkout = "https://pay.payos.vn/web/" + id;
        return new(orderCode, Long(data, "amount"), Long(data, "amountPaid"), Text(data, "status", 30), reference, paidAt, checkout);
    }

    public async Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
    {
        var credential = await Credential(destination, ct);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            new Uri(destination.Endpoint, "v2/payment-requests/" + orderCode.ToString(CultureInfo.InvariantCulture) + "/cancel"))
        { Content = JsonContent.Create(new { cancellationReason = "Unpaid purchase cancelled" }) };
        using var response = await Send(request, credential, ct);
        if (Text(response.RootElement, "code", 10) != "00") throw new BillingException(502, "PAYOS_CANCELLATION_NOT_CONFIRMED");
        var data = Data(response.RootElement, credential);
        if (Long(data, "orderCode") != orderCode) throw new BillingException(502, "PAYOS_RESULT_MISMATCH");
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
        if (credential.ClientId != destination.ClientId) throw new BillingException(422, "PAYOS_CREDENTIAL_NOT_CONFIGURED");
        return credential;
    }

    private async Task<JsonDocument> Send(HttpRequestMessage request, PayOsCredentials credential, CancellationToken ct)
    {
        request.Headers.Add("x-client-id", credential.ClientId);
        request.Headers.Add("x-api-key", credential.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) throw new BillingException(502, "PAYOS_HTTP_ERROR");
            var json = await response.Content.ReadAsStringAsync(ct);
            if (json.Length > 65536) throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
            var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            if (document.RootElement.ValueKind != JsonValueKind.Object) { document.Dispose(); throw new BillingException(502, "PAYOS_RESPONSE_INVALID"); }
            return document;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new BillingException(503, "PAYOS_TIMEOUT"); }
        catch (HttpRequestException) { throw new BillingException(502, "PAYOS_UNAVAILABLE"); }
        catch (JsonException) { throw new BillingException(502, "PAYOS_RESPONSE_INVALID"); }
        // Never log/copy raw provider response, HttpRequestException text or credentials.
    }

    private static JsonElement Data(JsonElement root, PayOsCredentials credential)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        if (!root.TryGetProperty("signature", out var signature) || signature.ValueKind != JsonValueKind.String ||
            !PayOsProtocol.Matches(signature.GetString(), PayOsProtocol.DataInput(data), credential.ChecksumKey))
            throw new BillingException(502, "PAYOS_RESPONSE_SIGNATURE_INVALID");
        return data;
    }

    /// <summary>ISO-8601 with offset, or PayOS's "yyyy-MM-dd HH:mm:ss" in Vietnam time.</summary>
    internal static DateTimeOffset? Time(string value)
    {
        if (value.Contains('T') && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact)) return exact;
        return DateTime.TryParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            ? new DateTimeOffset(local, Vietnam) : null;
    }

    private static string Text(JsonElement root, string key, int max)
    {
        if (!root.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String) throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        var text = value.GetString()!;
        if (text.Length == 0 || text.Length > max || text.Any(char.IsControl)) throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        return text;
    }

    private static long Long(JsonElement root, string key)
    {
        if (!root.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number) || number < 0)
            throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        return number;
    }
}
