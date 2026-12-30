using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Infrastructure.Messaging;

public sealed class MemberBenefitBaselineWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<MemberBenefitBaselineWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue<bool>("MembershipBenefits:BaselineWorkerEnabled")) return;
        var seconds = config.GetValue<int>("MembershipBenefits:BaselinePollSeconds");
        var batch = config.GetValue<int>("MembershipBenefits:BaselineBatchSize");
        if (seconds <= 0 || batch <= 0) throw new InvalidOperationException("MembershipBenefits baseline worker limits are required.");
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        var offset = 0; var first = true;
        try
        {
            while (first || await timer.WaitForNextTickAsync(stoppingToken))
            {
                first = false;
                try
                {
                    using var scope = scopes.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
                    var boundary = scope.ServiceProvider.GetRequiredService<IMemberBenefitBoundary>();
                    var pairs = await db.BusinessNeedScopes.Where(s => db.BusinessNeeds.Any(n => n.BusinessNeedId == s.BusinessNeedId && n.Status == BusinessNeedStatus.ACTIVE))
                        .Join(db.BusinessNeeds, s => s.BusinessNeedId, n => n.BusinessNeedId, (s, n) => new { s.TenantId, n.CompanyId })
                        .Where(pair => db.Memberships.Any(m => m.TenantId == pair.TenantId && m.CompanyId == pair.CompanyId && m.Status == "ACTIVE"))
                        .Distinct().OrderBy(x => x.TenantId).ThenBy(x => x.CompanyId).Skip(offset).Take(batch).ToArrayAsync(stoppingToken);
                    foreach (var pair in pairs)
                    {
                        var ids = await db.BusinessNeeds.AsNoTracking().Where(n => n.Status == BusinessNeedStatus.ACTIVE && n.CompanyId == pair.CompanyId
                            && n.Scopes.Any(s => s.TenantId == pair.TenantId)).Select(n => n.BusinessNeedId).ToArrayAsync(stoppingToken);
                        try
                        {
                            await boundary.RegisterExistingAsync(pair.TenantId, pair.CompanyId, "B2B_ACTIVE_BUSINESS_NEED",
                                ids.Select(x => x.ToString("N")).ToArray(), stoppingToken);
                        }
                        catch (RequestFailure error) when (error.Code is "MEMBERSHIP_NOT_ACTIVE" or "ACTIVE_COMPANY_REQUIRED" or "TENANT_NOT_ACTIVE")
                        {
                            // The refusal concerns this company or association only: the others in the batch must still be counted.
                            // Membership can change without a B2B request refreshing its projection.
                            // Repair the snapshot so later polls exclude cancelled/suspended memberships.
                            await scope.ServiceProvider.GetRequiredService<ICompanyAuthority>().RefreshAsync(pair.CompanyId, stoppingToken);
                            logger.LogInformation("Membership benefit synchronization skipped for tenant {TenantId}, company {CompanyId}: {Code}; company projection refreshed.",
                                pair.TenantId, pair.CompanyId, error.Code);
                        }
                    }
                    offset = pairs.Length < batch ? 0 : checked(offset + batch);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                { logger.LogWarning("Membership benefit background synchronization deferred: {Message}", error.Message); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
    }
}
