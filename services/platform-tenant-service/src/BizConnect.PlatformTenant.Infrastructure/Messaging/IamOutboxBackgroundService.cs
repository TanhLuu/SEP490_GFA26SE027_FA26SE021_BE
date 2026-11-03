

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BizConnect.PlatformTenant.Infrastructure.External;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
public sealed class IamOutboxBackgroundService(IServiceScopeFactory scopeFactory, IOptions<OutboxProcessorOptions> options, ILogger<IamOutboxBackgroundService> logger) : BackgroundService
{
    private readonly OutboxProcessorOptions _options = options.Value;
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            logger.LogInformation("IAM outbox processor is disabled.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.IntegrationEvents.Commands.PublishIamEvents.PublishIamEventsCommand(), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "IAM outbox processing iteration failed.");
            }

            await Task.Delay(TimeSpan.FromSeconds(_options.PollingDelaySeconds), stoppingToken);
        }
    }
}
