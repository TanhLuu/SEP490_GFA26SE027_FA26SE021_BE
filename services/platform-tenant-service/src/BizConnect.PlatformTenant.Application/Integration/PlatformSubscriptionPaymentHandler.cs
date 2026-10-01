using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Integration;

public sealed class PlatformSubscriptionPaymentHandler(
    ITenantActivationRepository repository,
    TimeProvider timeProvider) : IPlatformSubscriptionPaymentHandler
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task<VerifiedPaymentResult> HandleAsync(
        PlatformSubscriptionPaymentVerified payment,
        CancellationToken cancellationToken)
    {
        Validate(payment);
        var result = await repository.ProcessVerifiedPaymentAsync(
            payment,
            JsonSerializer.Serialize(payment, SerializerOptions),
            timeProvider.GetUtcNow(),
            cancellationToken);
        return new VerifiedPaymentResult(
            payment.EventId,
            result.Tenant.TenantId,
            result.Subscription.SubscriptionId,
            result.Subscription.BillingInvoiceId
                ?? throw new InvalidOperationException("Verified subscription has no invoice ID."),
            result.Tenant.Status.ToString(),
            result.Subscription.Status.ToString(),
            result.WasDuplicateEvent,
            result.WasAlreadyHandled);
    }

    private static void Validate(PlatformSubscriptionPaymentVerified payment)
    {
        if (payment.EventId == Guid.Empty
            || payment.InvoiceId == Guid.Empty
            || payment.TenantId == Guid.Empty
            || payment.SubscriptionId == Guid.Empty)
        {
            throw new ApplicationValidationException(
                "EventId, InvoiceId, TenantId and SubscriptionId are required.");
        }

        if (payment.PaymentReference?.Length > 200)
        {
            throw new ApplicationValidationException(
                "PaymentReference cannot exceed 200 characters.");
        }
    }
}
