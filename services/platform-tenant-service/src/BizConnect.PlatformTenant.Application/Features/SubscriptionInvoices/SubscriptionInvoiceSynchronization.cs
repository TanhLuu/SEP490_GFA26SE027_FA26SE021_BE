using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.Application.Features.SubscriptionInvoices;
/// <summary>Applies a voided, unpaid Billing invoice to its pending term: the purchase is cancelled and an initial
/// plan selection that only this term carried is released.</summary>
public sealed class SubscriptionInvoiceSynchronization(ISubscriptionInvoiceSource invoices, ISubscriptionInvoiceCancellationStore store, TimeProvider clock) : ISubscriptionInvoiceSynchronization
{
    public async Task SynchronizeAsync(Guid tenantId, Guid subscriptionId, Guid? expectedInvoiceId, CancellationToken ct)
    {
        var invoice = await invoices.GetAsync(tenantId, subscriptionId, ct);
        if (invoice.SourceType != "PLATFORM_SUBSCRIPTION" || invoice.SourceId != subscriptionId || invoice.TenantId != tenantId || invoice.PayerType != "TENANT" || invoice.PayerId != tenantId || invoice.PayeeType != "PLATFORM" || invoice.HasPayee || expectedInvoiceId is { } expected && invoice.InvoiceId != expected)
            throw new ConflictException("Billing invoice does not match the Platform subscription.");
        if (invoice.Status != "VOID")
            return;
        if (invoice.PaidAmount != 0)
            throw new ConflictException("A collected invoice cannot cancel a subscription.");
        await store.InTenantLockAsync(tenantId, async (tenant, token) =>
        {
            if (tenant is null)
                throw new NotFoundException("Tenant was not found.");
            var term = tenant.Subscriptions.SingleOrDefault(s => s.SubscriptionId == subscriptionId) ?? throw new NotFoundException("Subscription was not found.");
            if (invoice.TotalAmount != term.PlanVersion.PriceAmount)
                throw new ConflictException("Billing amount does not match the subscribed plan.");
            if (term.Status == TenantSubscriptionStatus.CANCELLED)
                return;
            if (term.Status != TenantSubscriptionStatus.PENDING_PAYMENT || term.BillingInvoiceId is not null)
                throw new ConflictException("A paid or active term cannot be cancelled by an unpaid invoice.");
            term.CancelUnpaidPurchase(clock.GetUtcNow());
            if (term.Operation == SubscriptionOperation.INITIAL)
            {
                var registration = await store.RegistrationAsync(tenantId, token);
                if (registration?.RequestedPlanVersionId == term.PlanVersionId && !tenant.Subscriptions.Any(s => s.SubscriptionId != term.SubscriptionId && s.Operation == SubscriptionOperation.INITIAL && s.Status != TenantSubscriptionStatus.CANCELLED))
                    registration.ClearInitialPlan(term.PlanVersionId, clock.GetUtcNow());
            }
        }, ct);
    }
}
