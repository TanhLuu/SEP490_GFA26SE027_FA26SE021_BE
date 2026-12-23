using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BizConnect.Tenancy;

using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusReconcilePurchase;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListPendingPayments;
using MediatR;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
/// <summary>Repairs delayed Billing deliveries using current, authenticated invoice evidence.</summary>
public sealed class PackagePaymentSynchronizationWorker(IServiceScopeFactory scopes, TenantWorkScopes tenants, ILogger<PackagePaymentSynchronizationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // One position per association: a busy one must not make the next skip its own purchases.
        var offsets = new Dictionary<TenantDataScope, int>();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    var association = TenantData.Current;
                    var offset = offsets.GetValueOrDefault(association);
                    Guid[] pending;
                    await using (var scope = scopes.CreateAsyncScope())
                        pending = await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListPendingPayments.ListPendingPaymentsQuery(offset), stoppingToken);
                    // Rotate past unpaid/deferred rows so they cannot starve later paid purchases.
                    offsets[association] = pending.Length < 50 ? 0 : offset + pending.Length;
                    foreach (var id in pending)
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                        timeout.CancelAfter(TimeSpan.FromSeconds(10));
                        try
                        {
                            await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusReconcilePurchase.BillingStatusReconcilePurchaseCommand(id), timeout.Token);
                        }
                        catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception)
                        {
                            logger.LogWarning("Package payment synchronization deferred. SubscriptionId={SubscriptionId}", id);
                        }
                    }
                }, () => logger.LogWarning("PackagePaymentSynchronizationWorker cycle failed for one association; the next cycle retries."), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Package payment scan unavailable; next cycle retries.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
