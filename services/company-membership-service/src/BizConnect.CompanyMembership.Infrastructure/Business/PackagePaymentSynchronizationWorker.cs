using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BizConnect.Tenancy;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

/// <summary>Repairs delayed Billing deliveries using current, authenticated invoice evidence.</summary>
public sealed class PackagePaymentSynchronizationWorker(IServiceScopeFactory scopes, TenantWorkScopes tenants,
    ILogger<PackagePaymentSynchronizationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var offset = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    Guid[] pending;
                    await using (var scope = scopes.CreateAsyncScope())
                        pending = await scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>()
                            .MembershipPackageSubscriptions.AsNoTracking()
                            .Where(x => x.Status == PackageSubscriptionStatus.PENDING && x.BillingInvoiceId != null)
                            .OrderBy(x => x.CreatedAt).ThenBy(x => x.SubscriptionId)
                            .Skip(offset).Take(50).Select(x => x.SubscriptionId).ToArrayAsync(stoppingToken);
                    // Rotate past unpaid/deferred rows so they cannot starve later paid purchases.
                    offset = pending.Length < 50 ? 0 : offset + pending.Length;
                    foreach (var id in pending)
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                        timeout.CancelAfter(TimeSpan.FromSeconds(10));
                        try
                        {
                            await scope.ServiceProvider.GetRequiredService<BillingInvoiceStatusHandler>()
                                .ReconcilePurchaseAsync(id, timeout.Token);
                        }
                        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                        catch (Exception)
                        {
                            logger.LogWarning("Package payment synchronization deferred. SubscriptionId={SubscriptionId}", id);
                        }
                    }
                }, () => logger.LogWarning("PackagePaymentSynchronizationWorker cycle failed for one association; the next cycle retries."), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Package payment scan unavailable; next cycle retries."); }
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
