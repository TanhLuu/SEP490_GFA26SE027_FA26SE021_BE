using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BizConnect.Tenancy;

using BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListAiTenants;
using MediatR;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
/// <summary>Refresh public owner projections, including revoked/inactive memberships.</summary>
public sealed class AiMembershipSyncWorker(IServiceScopeFactory scopes, TenantWorkScopes tenants, IConfiguration config, ILogger<AiMembershipSyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(config["AiContext:BaseUrl"]))
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    Guid? after = null;
                    while (!stoppingToken.IsCancellationRequested)
                    {
                        using var scope = scopes.CreateScope();
                        var tenants = await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Queries.ListAiTenants.ListAiTenantsQuery(after), stoppingToken);
                        if (tenants.Length == 0)
                            break;
                        foreach (var tenant in tenants)
                        {
                            try
                            {
                                int? page = 1;
                                do
                                {
                                    var result = await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext.SyncAiContextCommand(tenant, page.Value, 50, 1), stoppingToken);
                                    page = result.NextPage;
                                }
                                while (page is not null && !stoppingToken.IsCancellationRequested);
                            }
                            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
                            {
                                throw;
                            }
                            catch (Exception)
                            {
                                logger.LogWarning("AI public membership sync failed for tenant {TenantId}; next cycle retries.", tenant);
                            }
                        }

                        after = tenants[^1];
                    }
                }, () => logger.LogWarning("AiMembershipSyncWorker cycle failed for one association; the next cycle retries."), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("AI membership projection cycle unavailable; next cycle retries.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
