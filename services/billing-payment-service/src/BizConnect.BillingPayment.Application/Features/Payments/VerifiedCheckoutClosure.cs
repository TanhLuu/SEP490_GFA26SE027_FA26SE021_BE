using BizConnect.BillingPayment.Domain.Entities;

namespace BizConnect.BillingPayment.Application.Features.Payments;

/// <summary>Provider evidence bound to immutable checkout identity, rechecked after acquiring the invoice lock.</summary>
public sealed record VerifiedCheckoutClosure(Guid InvoiceId, long Version, IReadOnlyList<CheckoutClosure> Attempts);

public sealed record CheckoutClosure(Guid IntentId, Guid InvoiceId, Guid RequestId, Guid PayoutAccountId,
    string? Merchant, string? Order, decimal Amount, PayOsPaymentState? State)
{
    public static CheckoutClosure Capture(PaymentIntent intent, PayOsPaymentState? state) => new(
        intent.PaymentIntentId, intent.InvoiceId, intent.ClientRequestId, intent.PayoutAccountId,
        intent.DestinationReferenceSnapshot, intent.ProviderReference, intent.RequestedAmount, state);

    public bool Matches(PaymentIntent intent) => IntentId == intent.PaymentIntentId && InvoiceId == intent.InvoiceId &&
        RequestId == intent.ClientRequestId && PayoutAccountId == intent.PayoutAccountId &&
        Merchant == intent.DestinationReferenceSnapshot && Order == intent.ProviderReference && Amount == intent.RequestedAmount;
}
