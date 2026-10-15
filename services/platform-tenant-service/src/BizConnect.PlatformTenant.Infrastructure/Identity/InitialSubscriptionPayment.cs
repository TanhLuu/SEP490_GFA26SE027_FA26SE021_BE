using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

// Registration ownership is the sole narrow delegation before AA activation.
public sealed class InitialSubscriptionPayment(PlatformTenantDbContext db, ICurrentAccount actor, PlatformMachineClient billing) : IInitialSubscriptionPayment
{
    public Task<JsonElement> GetInvoiceAsync(Guid registrationId, CancellationToken ct) => SendAsync(registrationId, null, ct);
    public Task<JsonElement> CreateIntentAsync(Guid registrationId, Guid clientRequestId, CancellationToken ct) => clientRequestId == Guid.Empty
        ? throw new ApplicationValidationException("ClientRequestId is required.") : SendAsync(registrationId, clientRequestId, ct);
    private async Task<JsonElement> SendAsync(Guid registrationId, Guid? requestId, CancellationToken ct)
    {
        if (!actor.IsAuthenticated || actor.AccountId is null) throw new ForbiddenException("Authentication is required.");
        var registration = await db.AssociationRegistrations.AsNoTracking().SingleOrDefaultAsync(r => r.AssociationRegistrationId == registrationId
            && r.SubmittedByAccountId == actor.AccountId, ct) ?? throw new NotFoundException("Registration was not found.");
        if (registration.Status != AssociationRegistrationStatus.ESTABLISHED || registration.ApprovedTenantId is not { } tenant)
            throw new ConflictException("Initial payment requires an association created by Super Admin.");
        var subscription = await db.TenantSubscriptions.AsNoTracking().SingleOrDefaultAsync(s => s.TenantId == tenant && s.Operation == SubscriptionOperation.INITIAL, ct)
            ?? throw new ConflictException("Select an initial subscription plan before payment.");
        var state = await db.Tenants.AsNoTracking().Where(t => t.TenantId == tenant).Select(t => t.Status).SingleAsync(ct);
        if (requestId is not null && (subscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT || state is not (TenantStatus.PENDING or TenantStatus.PROVISIONING)))
            throw new ConflictException("Initial payment is no longer available.");
        var path = $"api/internal/billing/platform-subscription-invoices/by-source/{subscription.SubscriptionId:D}";
        if (requestId is not null) path += "/payment-intents";
        path += $"?tenantId={tenant:D}";
        try
        {
            return await billing.SendAsync("Billing", requestId is null ? HttpMethod.Get : HttpMethod.Post, path, tenant,
                requestId is null ? "billing.platform-subscription.read" : "billing.platform-subscription.read billing.platform-subscription.pay",
                requestId is null ? null : new { ClientRequestId = requestId }, ct);
        }
        catch (HttpRequestException) { throw new ServiceUnavailableException("Initial billing is temporarily unavailable."); }
    }
}
