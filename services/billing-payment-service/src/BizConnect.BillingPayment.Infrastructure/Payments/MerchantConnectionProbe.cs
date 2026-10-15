using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.Extensions.Configuration;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

// Read-only provider queries. Never creates a checkout, confirms a webhook or changes a payment.
public sealed class MerchantConnectionProbe(HttpClient http, IConfiguration configuration)
    : IMerchantConnectionProbe
{
    public async Task<bool> TestAsync(PaymentProvider provider, string merchant, MerchantSecrets keys, CancellationToken ct)
    {
        var queryId = Guid.NewGuid().ToString("N");
        using var request = new HttpRequestMessage();
        var endpoint = configuration["PayOS:BaseUrl"] ?? "https://api-merchant.payos.vn/";
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var api) || api.Scheme != "https" || api.UserInfo.Length != 0 ||
            api.AbsolutePath != "/" || api.Query.Length != 0 || api.Fragment.Length != 0)
            throw new BillingException(503, "PAYOS_ENDPOINT_INVALID");
        request.Method = HttpMethod.Get;
        request.RequestUri = new Uri(api, "v2/payment-requests/" + queryId);
        request.Headers.Add("x-client-id", merchant);
        request.Headers.Add("x-api-key", keys.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new BillingException(422, "MERCHANT_TEST_AUTHENTICATION_FAILED");
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new BillingException(429, "MERCHANT_TEST_RATE_LIMITED");
            if (!response.IsSuccessStatusCode) throw new BillingException(503, "MERCHANT_TEST_UNAVAILABLE");
            var json = await response.Content.ReadAsStringAsync(ct);
            if (json.Length > 65536) throw new BillingException(502, "MERCHANT_TEST_RESPONSE_INVALID");
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            Object(root);
            var payOsCode = Text(root, "code");
            if (payOsCode == "231" || payOsCode == "101" && MissingPayOsLink(root))
                return false; // Missing link: reachable, checksum key remains unverified.
            if (payOsCode != "00") throw new BillingException(422, "MERCHANT_TEST_REJECTED");
            if (!root.TryGetProperty("data", out var data)) throw new BillingException(502, "MERCHANT_TEST_RESPONSE_INVALID");
            Object(data);
            if (Text(data, "id") != queryId || !PayOsProtocol.Matches(Text(root, "signature"), PayOsProtocol.DataInput(data), keys.ChecksumKey!))
                throw new BillingException(422, "MERCHANT_TEST_SIGNATURE_INVALID");
            return true;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new BillingException(503, "MERCHANT_TEST_TIMEOUT"); }
        catch (HttpRequestException) { throw new BillingException(503, "MERCHANT_TEST_UNAVAILABLE"); }
        catch (JsonException) { throw new BillingException(502, "MERCHANT_TEST_RESPONSE_INVALID"); }
    }
    private static bool MissingPayOsLink(JsonElement root)
    {
        // Live PayOS lookup also returns 101 for an unknown link ID. Do not accept every 101:
        // only its missing-payment message is a reachability result, never proof of valid credentials.
        if (!root.TryGetProperty("desc", out var description) || description.ValueKind != JsonValueKind.String)
            return false;
        var text = description.GetString();
        return text is { Length: > 0 and <= 256 } && !text.Any(char.IsControl) &&
            (text.Contains("mã thanh toán không tồn tại", StringComparison.OrdinalIgnoreCase) ||
             text.Contains("payment link not found", StringComparison.OrdinalIgnoreCase));
    }
    private static void Object(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Select(x => x.Name).Distinct(StringComparer.Ordinal).Count() != value.EnumerateObject().Count())
            throw new BillingException(502, "MERCHANT_TEST_RESPONSE_INVALID");
    }
    private static string Text(JsonElement value, string key)
    {
        if (!value.TryGetProperty(key, out var field) || field.ValueKind != JsonValueKind.String || field.GetString() is not { Length: > 0 and <= 256 } text || text.Any(char.IsControl))
            throw new BillingException(502, "MERCHANT_TEST_RESPONSE_INVALID");
        return text;
    }
}
