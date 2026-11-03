using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
public sealed class SubscriptionTermWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<SubscriptionTermWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!bool.TryParse(configuration["SubscriptionTransition:Enabled"], out var enabled) || !enabled)
            return;
        var seconds = int.TryParse(configuration["SubscriptionTransition:PollingSeconds"], out var interval) ? interval : 30;
        var batch = int.TryParse(configuration["SubscriptionTransition:BatchSize"], out var size) ? size : 50;
        if (seconds is < 1 or > 3600 || batch is < 1 or > 500)
            throw new InvalidOperationException("SubscriptionTransition polling/batch configuration is invalid.");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var changed = await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.SubscriptionTransitionDue.SubscriptionTransitionDueCommand(batch), stoppingToken);
                if (changed > 0)
                    logger.LogInformation("Transitioned {Count} subscription terms.", changed);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogError(error, "Subscription term transition failed; retry on next polling cycle.");
            }

            await Task.Delay(TimeSpan.FromSeconds(seconds), stoppingToken);
        }
    }
}
