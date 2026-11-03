using System.Text.Json;

namespace BizConnect.BillingPayment.Application.Features.Payments;
// Whitelist provider facts; never retain raw responses, signatures or credentials.
public sealed record PayOsTransfer(string Reference, long Amount, DateTimeOffset? OccurredAt);
public sealed record PayOsPaymentDetails(string? PaymentLinkId, string? Description, DateTimeOffset? CreatedAt, DateTimeOffset? CancelledAt, string? CancellationReason, long? AmountRemaining, IReadOnlyList<PayOsTransfer> Transactions)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public string Serialize() => JsonSerializer.Serialize(this, Json);
    public static PayOsPaymentDetails? Read(string? value) => value is null ? null : JsonSerializer.Deserialize<PayOsPaymentDetails>(value, Json);
}
