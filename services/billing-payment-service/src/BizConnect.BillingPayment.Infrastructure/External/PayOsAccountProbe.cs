using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace BizConnect.BillingPayment.Infrastructure.External;
/// <summary>
/// Asks PayOS which bank account the merchant keys pay out to. PayOS only states it in the signed answer to a new payment
/// request, so a 2,000 VND request expiring in 10 minutes is created and cancelled at once; nobody is asked to pay it.
/// The create answer's signed `data` carries `bin`, `accountNumber` (in full) and `accountName`
/// (https://payos.vn/docs/api/, "Tạo link thanh toán", checked 12/11/2026). Never logs or returns raw provider bodies or credentials.
/// </summary>
public sealed class PayOsAccountProbe(HttpClient http, IPayOsRuntime runtime) : IPayOsAccountProbe
{
    public async Task<PayOsBankAccount> ProbeAsync(string merchantId, MerchantSecrets keys, CancellationToken ct)
    {
        // Endpoint and return URLs come from configuration; the reference is only a well-formed placeholder here.
        var destination = await runtime.DestinationAsync(merchantId, PayoutReferences.Of(Guid.NewGuid()), ct);
        var order = new PayOsOrder(PaymentProviderRules.RandomOrderCode(), 2000, "BizConnect kiem tra", DateTimeOffset.UtcNow.AddMinutes(10));
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(destination.Endpoint, "v2/payment-requests"))
        {
            Content = JsonContent.Create(new { orderCode = order.OrderCode, amount = order.Amount, description = order.Description, expiredAt = order.ExpiresAt!.Value.ToUnixTimeSeconds(), cancelUrl = destination.CancelUrl.AbsoluteUri, returnUrl = destination.ReturnUrl.AbsoluteUri, signature = PayOsProtocol.Sign(PayOsProtocol.CreateInput(destination, order), keys.ChecksumKey!) })
        };
        PayOsBankAccount bank;
        using (var document = await SendAsync(request, merchantId, keys, ct))
        {
            var root = document.RootElement;
            // Wrong client ID / API key: PayOS answers with an error code instead of a payment request.
            if (!root.TryGetProperty("code", out var code) || code.ValueKind != JsonValueKind.String || code.GetString() != "00"
                || !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                throw new BillingException(422, "PAYOS_CREDENTIAL_REJECTED");
            // Wrong checksum key: the answer's signature does not match.
            if (!root.TryGetProperty("signature", out var signature) || signature.ValueKind != JsonValueKind.String || !PayOsProtocol.Matches(signature.GetString(), PayOsProtocol.DataInput(data), keys.ChecksumKey!))
                throw new BillingException(422, "PAYOS_CHECKSUM_KEY_REJECTED");
            bank = new(Text(data, "bin", 20), Text(data, "accountNumber", 40), Text(data, "accountName", 200));
        }
        await CancelAsync(destination, order.OrderCode, merchantId, keys);
        return bank;
    }

    // Best effort: an uncancelled test request simply expires after 10 minutes.
    private async Task CancelAsync(PayOsDestination destination, long orderCode, string merchantId, MerchantSecrets keys)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var cancel = new HttpRequestMessage(HttpMethod.Post, new Uri(destination.Endpoint, "v2/payment-requests/" + orderCode.ToString(CultureInfo.InvariantCulture) + "/cancel"))
            {
                Content = JsonContent.Create(new { cancellationReason = "BizConnect account check" })
            };
            using var _ = await SendAsync(cancel, merchantId, keys, timeout.Token);
        }
        catch (Exception e) when (e is BillingException or OperationCanceledException)
        {
        }
    }

    private async Task<JsonDocument> SendAsync(HttpRequestMessage request, string merchantId, MerchantSecrets keys, CancellationToken ct)
    {
        request.Headers.Add("x-client-id", merchantId);
        request.Headers.Add("x-api-key", keys.ApiKey);
        try
        {
            using var response = await http.SendAsync(request, ct);
            if ((int)response.StatusCode is 401 or 403)
                throw new BillingException(422, "PAYOS_CREDENTIAL_REJECTED");
            if (!response.IsSuccessStatusCode)
                throw new BillingException(503, "PAYOS_UNAVAILABLE");
            var json = await response.Content.ReadAsStringAsync(ct);
            if (json.Length > 65536)
                throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
            var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            if (document.RootElement.ValueKind == JsonValueKind.Object)
                return document;
            document.Dispose();
            throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new BillingException(503, "PAYOS_TIMEOUT");
        }
        catch (HttpRequestException)
        {
            throw new BillingException(503, "PAYOS_UNAVAILABLE");
        }
        catch (JsonException)
        {
            throw new BillingException(502, "PAYOS_RESPONSE_INVALID");
        }
    }

    private static string Text(JsonElement data, string key, int max)
    {
        if (!data.TryGetProperty(key, out var value) || value.ValueKind != JsonValueKind.String || value.GetString() is not { Length: > 0 } text || text.Length > max || text.Any(char.IsControl))
            throw new BillingException(502, "PAYOS_BANK_ACCOUNT_UNKNOWN");
        return text;
    }
}
