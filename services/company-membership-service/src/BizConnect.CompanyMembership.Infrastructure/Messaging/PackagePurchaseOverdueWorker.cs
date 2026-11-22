using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BizConnect.Tenancy;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListOverduePurchases;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue;
using MediatR;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
/// <summary>
/// Cancels package purchases still unpaid after their due date, through Billing like the business cancelling them. A
/// purchase PayOS already holds money for is left to the payment flow and looked at again only after a pause.
/// </summary>
public sealed class PackagePurchaseOverdueWorker(IServiceScopeFactory scopes, TenantWorkScopes tenants, TimeProvider clock, ILogger<PackagePurchaseOverdueWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Cycle = TimeSpan.FromMinutes(5), Pause = TimeSpan.FromHours(1);
    private readonly Dictionary<Guid, DateTimeOffset> paused = [];
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    var now = clock.GetUtcNow();
                    foreach (var key in paused.Where(x => x.Value <= now).Select(x => x.Key).ToArray())
                        paused.Remove(key);
                    var skip = paused.Keys.ToArray();
                    Guid[] due;
                    using (var scope = scopes.CreateScope())
                        due = await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListOverduePurchases.ListOverduePurchasesQuery(now, skip), stoppingToken);
                    foreach (var id in due)
                    {
                        // One scope per purchase: a failed Billing call never leaves tracked state for the next one.
                        using var scope = scopes.CreateScope();
                        try
                        {
                            if (!await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue.PackageExpireOverdueCommand(id), stoppingToken))
                                paused[id] = clock.GetUtcNow() + Pause;
                        }
                        catch (BusinessException failure)
                        {
                            paused[id] = clock.GetUtcNow() + Pause;
                            logger.LogWarning("Overdue package purchase {SubscriptionId} not cancelled: {Code}.", id, failure.Code);
                        }
                    }
                }, () => logger.LogWarning("PackagePurchaseOverdueWorker cycle failed for one association; the next cycle retries."), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Overdue package purchase scan unavailable; next cycle retries.");
            }

            try
            {
                await Task.Delay(Cycle, stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
