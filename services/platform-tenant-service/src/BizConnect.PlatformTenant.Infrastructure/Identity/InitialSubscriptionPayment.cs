using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

// Registration ownership is the sole narrow delegation before AA activation.
public sealed class InitialSubscriptionPayment(PlatformTenantDbContext db, ICurrentAccount actor, PlatformMachineClient billing, ISubscriptionRepository subscriptions, TimeProvider clock, BizConnect.PlatformTenant.Application.Integration.ISubscriptionInvoiceSynchronization? synchronization = null) : IInitialSubscriptionPayment
{
    public Task<JsonElement> GetInvoiceAsync(Guid registrationId, CancellationToken ct) => SendAsync(registrationId, null, ct);
    public Task<JsonElement> CreateIntentAsync(Guid registrationId, Guid clientRequestId, CancellationToken ct, string? returnOrigin = null, string? returnPath = null) => clientRequestId == Guid.Empty
        ? throw new ApplicationValidationException("ClientRequestId is required.") : SendAsync(registrationId, clientRequestId, ct, returnOrigin, returnPath: returnPath);
    public Task<JsonElement> RefreshIntentAsync(Guid registrationId, Guid intentId, CancellationToken ct) => intentId == Guid.Empty
        ? throw new ApplicationValidationException("PaymentIntentId is required.") : SendAsync(registrationId, null, ct, intentId: intentId);
    public async Task CancelAsync(Guid registrationId, Guid subscriptionId, CancellationToken ct)
    {
        if (subscriptionId == Guid.Empty) throw new ApplicationValidationException("Mã khoản mua không hợp lệ.");
        if (!actor.IsAuthenticated || actor.AccountId is null) throw new ForbiddenException("Authentication is required.");
        var registration = await db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(r => r.AssociationRegistrationId == registrationId && r.SubmittedByAccountId == actor.AccountId, ct)
            ?? throw new NotFoundException("Registration was not found.");
        var term = await db.TenantSubscriptions.AsNoTracking().SingleOrDefaultAsync(s => s.TenantId == registration.ApprovedTenantId
            && s.SubscriptionId == subscriptionId && s.Operation == SubscriptionOperation.INITIAL, ct)
            ?? throw new ConflictException("Không có kỳ gói đầu đang chờ thanh toán.");
        if (term.Status == TenantSubscriptionStatus.CANCELLED) return;
        if (term.Status != TenantSubscriptionStatus.PENDING_PAYMENT) throw new ConflictException("Kỳ gói đầu không còn chờ thanh toán.");
        await subscriptions.CancelAsync(term.TenantId, term.SubscriptionId, BizConnect.PlatformTenant.Application.Tenants.SubscriptionCancellationReasons.InitialPurchaseCancelled, clock.GetUtcNow(), ct);
    }

    private async Task<JsonElement> SendAsync(Guid registrationId, Guid? requestId, CancellationToken ct, string? returnOrigin = null, Guid? intentId = null, string? returnPath = null)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null) throw new ForbiddenException("Authentication is required.");
        var registration = await db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(r => r.AssociationRegistrationId == registrationId
            && r.SubmittedByAccountId == actor.AccountId, ct) ?? throw new NotFoundException("Registration was not found.");
        if (registration.Status != AssociationRegistrationStatus.ESTABLISHED || registration.ApprovedTenantId is not { } tenant)
            throw new ConflictException("Initial payment requires an association created by Super Admin.");
        var subscription = await db.TenantSubscriptions.AsNoTracking().Where(s => s.TenantId == tenant && s.Operation == SubscriptionOperation.INITIAL)
            .OrderByDescending(s => s.CreatedAt).FirstOrDefaultAsync(ct)
            ?? throw new ConflictException("Select an initial subscription plan before payment.");
        var state = await db.Tenants.AsNoTracking().Where(t => t.TenantId == tenant).Select(t => t.Status).SingleAsync(ct);
        if (requestId is not null && (subscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT || state is not (TenantStatus.PENDING or TenantStatus.PROVISIONING)))
            throw new ConflictException("Initial payment is no longer available.");
        var path = $"api/internal/billing/platform-subscription-invoices/by-source/{subscription.SubscriptionId:D}";
        if (requestId is not null) path += "/payment-intents";
        if (intentId is not null) path += $"/payment-intents/{intentId:D}/refresh";
        path += $"?tenantId={tenant:D}";
        try
        {
            var result = await billing.SendAsync("Billing", requestId is null && intentId is null ? HttpMethod.Get : HttpMethod.Post, path, tenant,
                requestId is null && intentId is null ? "billing.platform-subscription.read" : "billing.platform-subscription.read billing.platform-subscription.pay",
                requestId is null ? null : new { ClientRequestId = requestId, ReturnOrigin = returnOrigin, ReturnPath = returnPath, RegistrationId = registrationId }, ct);
            if (intentId is not null && synchronization is not null) await synchronization.SynchronizeAsync(tenant, subscription.SubscriptionId, null, ct);
            return result;
        }
        catch (HttpRequestException) { throw new ServiceUnavailableException("Initial billing is temporarily unavailable."); }
    }
}
