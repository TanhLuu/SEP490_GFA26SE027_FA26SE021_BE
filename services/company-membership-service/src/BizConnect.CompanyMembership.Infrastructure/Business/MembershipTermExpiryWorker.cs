using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BizConnect.Tenancy;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed class MembershipTermExpiryWorker(IServiceScopeFactory scopes, TenantWorkScopes tenants, TimeProvider clock,
    ILogger<MembershipTermExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    using var scope = scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
                    var store = scope.ServiceProvider.GetRequiredService<ICompanyStore>();
                    var now = clock.GetUtcNow();
                    var scheduled = await db.MembershipPackageSubscriptions.AsNoTracking()
                        .Where(term => term.Status == PackageSubscriptionStatus.PAID && term.ReplacedAt == null && term.StartsAt <= now && term.EndsAt > now && term.BillingInvoiceId != null)
                        .Join(db.Memberships.Where(member => member.Status == MembershipStatus.ACTIVE),
                            term => term.MembershipId, member => member.MembershipId,
                            (term, member) => new { term, member })
                        .Where(x => x.member.BillingInvoiceId != x.term.BillingInvoiceId)
                        .OrderByDescending(x => x.term.StartsAt).Take(100)
                        .Select(x => new { x.member.MembershipId, x.member.TenantId }).ToArrayAsync(stoppingToken);
                    var activation = scope.ServiceProvider.GetRequiredService<BillingInvoiceStatusHandler>();
                    foreach (var row in scheduled)
                        await activation.AdvanceScheduledAsync(row.MembershipId, row.TenantId, stoppingToken);
                    var expired = await db.Memberships.AsNoTracking()
                        .Where(x => x.Status == MembershipStatus.ACTIVE && x.EndsAt != null && x.EndsAt <= now)
                        .OrderBy(x => x.EndsAt).Take(100).Select(x => new { x.MembershipId, x.TenantId }).ToArrayAsync(stoppingToken);
                    foreach (var row in expired)
                        await store.SerializedAsync(row.TenantId, async () =>
                        {
                            var member = await store.LockMembershipAsync(row.MembershipId, row.TenantId, stoppingToken);
                            if (member?.Status != MembershipStatus.ACTIVE || member.EndsAt is null || member.EndsAt > clock.GetUtcNow()) return false;
                            var pending = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PENDING, stoppingToken);
                            // A renewal keeps its reserved quota slot, but no unpaid period grants active access.
                            member.Status = pending is null ? MembershipStatus.EXPIRED : MembershipStatus.PENDING_FEE;
                            if (pending is not null) member.BillingInvoiceId = pending.BillingInvoiceId;
                            member.UpdatedAt = clock.GetUtcNow(); store.Touch(member);
                            store.Add(MembershipBillingRules.History(member, "PACKAGE_TERM_ENDED", MembershipStatus.ACTIVE, null, member.UpdatedAt, "PACKAGE_TERM_ENDED"));
                            store.Add(MembershipBillingRules.Fact(member, "company.membership.expired.v1", new { member.MembershipId, member.TenantId, member.CompanyId }, member.UpdatedAt));
                            await store.SaveAsync(stoppingToken); return true;
                        }, stoppingToken);
                }, () => logger.LogWarning("MembershipTermExpiryWorker cycle failed for one association; the next cycle retries."), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Membership term expiry unavailable; next cycle retries."); }
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
