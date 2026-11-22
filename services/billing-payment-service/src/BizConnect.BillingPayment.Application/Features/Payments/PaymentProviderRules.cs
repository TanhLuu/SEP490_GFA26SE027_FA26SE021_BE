using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace BizConnect.BillingPayment.Application.Features.Payments;
public static class PaymentProviderRules
{
    private const long MaxSafeOrderCode = 9007199254740991; // PayOS order codes must stay JavaScript-safe integers.
    public static void ValidateCancellation(PaymentIntent intent, PayOsPaymentState state, string source = "EVENT")
    {
        BillingActor.Require(state.OrderCode == OrderCode(intent) && state.Amount == intent.RequestedAmount, 409, "PAYOS_RESULT_MISMATCH");
        BillingActor.Require(state.AmountPaid == 0 && state.Status != "PAID", 409, source + "_PAYMENT_ALREADY_COLLECTED");
        BillingActor.Require(state.Status is "PENDING" or "PROCESSING" or "CANCELLED" or "EXPIRED", 409, source + "_PAYMENT_CANCELLATION_PENDING");
    }

    public static PayOsOrder PayOsOrderOf(PaymentIntent intent, Invoice invoice) => new(OrderCode(intent), checked((long)intent.RequestedAmount), "BC" + intent.PaymentIntentId.ToString("N")[..7].ToUpperInvariant(), intent.ExpiresAt, invoice.InvoiceNumber);
    public static long RandomOrderCode()
    {
        var code = BitConverter.ToInt64(RandomNumberGenerator.GetBytes(8)) & MaxSafeOrderCode;
        return code == 0 ? 1 : code;
    }

    public static long OrderCode(PaymentIntent intent) => long.TryParse(intent.ProviderReference, NumberStyles.None, CultureInfo.InvariantCulture, out var code) && code is> 0 and <= MaxSafeOrderCode ? code : throw new BillingException(409, "PAYOS_RESULT_MISMATCH");
    public static void CaptureDetails(PaymentIntent intent, PayOsPaymentDetails details)
    {
        var old = PayOsPaymentDetails.Read(intent.ProviderDetails);
        BillingActor.Require(old?.PaymentLinkId is null || details.PaymentLinkId is null || old.PaymentLinkId == details.PaymentLinkId, 409, "PAYOS_RESULT_MISMATCH");
        intent.ProviderDetails = (details with
        {
            PaymentLinkId = details.PaymentLinkId ?? old?.PaymentLinkId,
            Description = details.Description ?? old?.Description,
            CreatedAt = details.CreatedAt ?? old?.CreatedAt,
            CancelledAt = details.CancelledAt ?? old?.CancelledAt,
            CancellationReason = details.CancellationReason ?? old?.CancellationReason
        }

        ).Serialize();
    }
}
