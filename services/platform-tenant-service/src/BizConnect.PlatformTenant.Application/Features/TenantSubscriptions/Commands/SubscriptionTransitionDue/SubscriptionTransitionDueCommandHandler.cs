using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionRules;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.SubscriptionTransitionDue;
public sealed class SubscriptionTransitionDueCommandHandler(ISubscriptionMaintenanceStore maintenance, ISubscriptionDetailStore details, ISubscriptionWriteStore writes, ISubscriptionSessionStore sessions, ISender mediator, TimeProvider clock, ILogger<SubscriptionTransitionDueCommandHandler>? logger = null) : IRequestHandler<SubscriptionTransitionDueCommand, int>
{
    public async Task<int> Handle(SubscriptionTransitionDueCommand r, CancellationToken ct)
    {
        if (r.batchSize is < 1 or > 500)
            throw new ApplicationValidationException("BatchSize must be between 1 and 500.");
        var now = clock.GetUtcNow();
        var batchSize = r.batchSize;
        var changed = await CancelOverdueAsync(now, batchSize, ct);
        await ScheduleRenewalNoticesAsync(now, batchSize, ct);
        var ids = await maintenance.DueTenantsAsync(now, batchSize, ct);
        foreach (var id in ids)
        {
            var changedTenant = await sessions.InTransactionAsync(async () =>
            {
                var tenant = RequiredTenant(await writes.LockTenantAsync(id, ct));
                if (tenant.Status == TenantStatus.CLOSED)
                    return false;
                // Fail visibly if ACTIVE periods overlap; never choose an arbitrary term.
                var active = tenant.Subscriptions.Where(s => s.Status == TenantSubscriptionStatus.ACTIVE).ToArray();
                if (active.Any(a => active.Any(b => a.SubscriptionId != b.SubscriptionId && a.StartsAt < b.EndsAt && b.StartsAt < a.EndsAt)))
                    throw new ConflictException("Inconsistent overlapping ACTIVE subscription periods.");
                var pending = tenant.Subscriptions.Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && s.BillingInvoiceId != null).ToArray();
                var immediate = await ReadInstructionsAsync(pending.Select(s => s.SubscriptionId).ToArray(), ct);
                if (tenant.Status == TenantStatus.ACTIVE)
                    foreach (var term in pending.Where(s => immediate.Contains(s.SubscriptionId)))
                        if (SubscriptionImmediateChangeRules.Apply(tenant, term, now))
                            changed++;
                foreach (var term in tenant.Subscriptions.Where(s => s.EndsAt <= now && (s.Status == TenantSubscriptionStatus.ACTIVE || (s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && !immediate.Contains(s.SubscriptionId) && s.BillingInvoiceId != null && s.Operation != SubscriptionOperation.INITIAL))))
                    if (term.FinishTerm(now))
                        changed++;
                var ready = tenant.Subscriptions.Where(s => s.Status == TenantSubscriptionStatus.PENDING_PAYMENT && !immediate.Contains(s.SubscriptionId) && s.Operation != SubscriptionOperation.INITIAL && s.BillingInvoiceId != null && s.StartsAt <= now && now < s.EndsAt).ToArray();
                if (ready.Length > 1 || (ready.Length == 1 && CurrentSubscriptionResolver.Resolve(tenant.Subscriptions, now) != null))
                    throw new ConflictException("Term activation would overlap an existing term.");
                foreach (var term in ready)
                    if (term.ActivateScheduled(now))
                        changed++;
                await writes.SaveAsync(ct);
                return true;
            }, ct);
            if (changedTenant)
                sessions.Clear();
        }

        return changed;
    }

    private async Task<int> CancelOverdueAsync(DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        var cutoff = now.AddDays(-SubscriptionPaymentDeadline.Days);
        var rows = await maintenance.OverdueAsync(now, cutoff, batchSize, ct);
        var changed = 0;
        foreach (var term in rows)
        {
            try
            {
                var result = await mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.CancelSubscriptionPurchase.CancelSubscriptionPurchaseCommand(term.TenantId, term.SubscriptionId, "Tự hủy yêu cầu quá hạn thanh toán.", now, true), ct);
                if (result.Status == TenantSubscriptionStatus.CANCELLED)
                    changed++;
            }
            catch (ConflictException)
            {
                logger?.LogWarning("Subscription {SubscriptionId} awaits payment reconciliation before expiry cancellation.", term.SubscriptionId);
            }
            catch (ServiceUnavailableException)
            {
                logger?.LogWarning("Subscription {SubscriptionId} cancellation will retry when Billing is available.", term.SubscriptionId);
            }
            finally
            {
                sessions.Clear();
            }
        }

        return changed;
    }

    private async Task ScheduleRenewalNoticesAsync(DateTimeOffset now, int batchSize, CancellationToken ct)
    {
        var terms = await maintenance.RenewalCandidatesAsync(now, batchSize, ct);
        foreach (var candidate in terms)
        {
            await sessions.InTransactionAsync(async () =>
            {
                var tenant = RequiredTenant(await writes.LockTenantAsync(candidate.TenantId, ct));
                var term = tenant.Subscriptions.Single(s => s.SubscriptionId == candidate.SubscriptionId);
                if (tenant.Status == TenantStatus.ACTIVE && SubscriptionRenewalNotice.Days(term, tenant.Subscriptions, now)is { } days)
                {
                    var notice = SubscriptionRenewalNotice.Create(term, days, now);
                    if (!await details.NoticeExistsAsync(notice.EventId, ct))
                        writes.Add(notice);
                }

                await writes.SaveAsync(ct);
                return 0;
            }, ct);
            sessions.Clear();
        }
    }

    private Task<HashSet<Guid>> ReadInstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.ReadImmediateInstructions.ReadImmediateInstructionsQuery(ids), ct);
}
