using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
/// <summary>
/// Keeps the AI Service's entitlement projection current without operator commands.
/// Each snapshot is a lease (AiEntitlement:ValiditySeconds), so every tenant is
/// re-evaluated well inside that window; plan, subscription, feature and lifecycle
/// changes therefore reach AI within one cycle.
/// </summary>
public sealed class AiEntitlementSyncWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<AiEntitlementSyncWorker> logger) : BackgroundService
{
    private const int PageSize = 100;
    private const int MaxPagesPerRun = 100;
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("AiEntitlement:AutoSyncEnabled", true))
            return;
        // Without an AI endpoint there is nothing to keep current (tests, partial local stacks).
        if (string.IsNullOrWhiteSpace(configuration["AiEntitlement:BaseUrl"]))
        {
            logger.LogInformation("AI entitlement auto-sync is idle: AiEntitlement:BaseUrl is not configured.");
            return;
        }

        var seconds = configuration.GetValue("AiEntitlement:SyncIntervalSeconds", 30);
        var validity = configuration.GetValue("AiEntitlement:ValiditySeconds", 120);
        if (seconds < 5 || seconds * 2 > validity)
            throw new InvalidOperationException("AiEntitlement:SyncIntervalSeconds must be at least 5 and at most half of ValiditySeconds.");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var sync = scope.ServiceProvider.GetRequiredService<MediatR.IMediator>();
                Guid? after = null;
                do
                {
                    var result = await sync.Send(new BizConnect.PlatformTenant.Application.Features.AiEntitlements.Commands.SynchronizeAiEntitlements.SynchronizeAiEntitlementsCommand(after, PageSize, MaxPagesPerRun), stoppingToken);
                    after = result.NextTenant;
                    if (result.Failed > 0)
                        logger.LogWarning("AI entitlement auto-sync: {Failed} tenants failed; retry on next full cycle.", result.Failed);
                }
                while (after is not null && !stoppingToken.IsCancellationRequested);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                // Message only: exceptions from the signed client never carry tokens or keys.
                logger.LogWarning("AI entitlement auto-sync failed ({Error}); retry on next cycle.", error.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromSeconds(seconds), stoppingToken);
        }
    }
}
