using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class SubscriptionInvoiceSynchronization(PlatformTenantDbContext db, PlatformMachineClient billing, TimeProvider clock)
    : ISubscriptionInvoiceSynchronization
{
    public async Task SynchronizeAsync(Guid tenantId, Guid subscriptionId, Guid? expectedInvoiceId, CancellationToken ct)
    {
        var detail = await billing.SendAsync("Billing", HttpMethod.Get,
            $"api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:D}?tenantId={tenantId:D}",
            tenantId, "billing.platform-subscription.read", null, ct);
        var invoice = detail.GetProperty("invoice");
        if (invoice.GetProperty("sourceType").GetString() != "PLATFORM_SUBSCRIPTION" || invoice.GetProperty("sourceId").GetGuid() != subscriptionId
            || invoice.GetProperty("tenantId").GetGuid() != tenantId || invoice.GetProperty("payerType").GetString() != "TENANT"
            || invoice.GetProperty("payerId").GetGuid() != tenantId || invoice.GetProperty("payeeType").GetString() != "PLATFORM"
            || invoice.GetProperty("payeeId").ValueKind != System.Text.Json.JsonValueKind.Null
            || expectedInvoiceId is { } expected && invoice.GetProperty("invoiceId").GetGuid() != expected)
            throw new ConflictException("Billing invoice does not match the Platform subscription.");
        if (invoice.GetProperty("status").GetString() != "VOID") return;
        if (invoice.GetProperty("paidAmount").GetDecimal() != 0) throw new ConflictException("A collected invoice cannot cancel a subscription.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.Tenants.AsQueryable();
        if (db.Database.IsNpgsql()) query = db.Tenants.FromSqlInterpolated($"SELECT * FROM tenants WHERE tenant_id = {tenantId} FOR UPDATE");
        var tenant = await query.Include(t => t.Subscriptions).ThenInclude(s => s.PlanVersion).AsSplitQuery()
            .SingleOrDefaultAsync(t => t.TenantId == tenantId, ct) ?? throw new NotFoundException("Tenant was not found.");
        var term = tenant.Subscriptions.SingleOrDefault(s => s.SubscriptionId == subscriptionId)
            ?? throw new NotFoundException("Subscription was not found.");
        if (invoice.GetProperty("totalAmount").GetDecimal() != term.PlanVersion.PriceAmount)
            throw new ConflictException("Billing amount does not match the subscribed plan.");
        if (term.Status == TenantSubscriptionStatus.CANCELLED) { await tx.CommitAsync(ct); return; }
        if (term.Status != TenantSubscriptionStatus.PENDING_PAYMENT || term.BillingInvoiceId is not null)
            throw new ConflictException("A paid or active term cannot be cancelled by an unpaid invoice.");
        term.CancelUnpaidPurchase(clock.GetUtcNow());
        if (term.Operation == SubscriptionOperation.INITIAL)
        {
            var registration = await db.AssociationRegistrations.SingleOrDefaultAsync(a => a.ApprovedTenantId == tenantId, ct);
            if (registration?.RequestedPlanVersionId == term.PlanVersionId && !tenant.Subscriptions.Any(s => s.SubscriptionId != term.SubscriptionId
                && s.Operation == SubscriptionOperation.INITIAL && s.Status != TenantSubscriptionStatus.CANCELLED))
                registration.ClearInitialPlan(term.PlanVersionId, clock.GetUtcNow());
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}
