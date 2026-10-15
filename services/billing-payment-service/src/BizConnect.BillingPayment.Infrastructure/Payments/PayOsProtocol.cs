using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Payments;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

// PayOS v2 merchant API: HMAC-SHA256 (hex, lower case) with the merchant checksum key.
// https://payos.vn/docs/api/ — create: "amount&cancelUrl&description&orderCode&returnUrl";
// webhook / response data: every field of `data`, sorted by key, joined as key=value with '&'.
public static class PayOsProtocol
{
    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string CreateInput(PayOsDestination destination, PayOsOrder order) =>
        $"amount={order.Amount.ToString(CultureInfo.InvariantCulture)}&cancelUrl={destination.CancelUrl.AbsoluteUri}" +
        $"&description={order.Description}&orderCode={order.OrderCode.ToString(CultureInfo.InvariantCulture)}&returnUrl={destination.ReturnUrl.AbsoluteUri}";

    public static string DataInput(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object) throw new ArgumentException("PayOS data must be an object.");
        return string.Join('&', data.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => p.Name + "=" + Value(p.Value)));
    }

    private static string Value(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => "",
        JsonValueKind.String => value.GetString() is "null" or "undefined" ? "" : value.GetString()!,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Number => value.GetRawText(),
        // Nested values are compared as JSON with keys sorted, like the official SDKs.
        _ => JsonSerializer.Serialize(Sorted(value), Compact)
    };

    private static object? Sorted(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal)
            .ToDictionary(p => p.Name, p => Sorted(p.Value)),
        JsonValueKind.Array => value.EnumerateArray().Select(Sorted).ToArray(),
        _ => value
    };

    public static string Sign(string input, string checksumKey) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(checksumKey), Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    public static bool Matches(string? signature, string input, string checksumKey)
    {
        if (signature is not { Length: 64 }) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(signature.ToLowerInvariant()),
            Encoding.ASCII.GetBytes(Sign(input, checksumKey)));
    }
}
