using BizConnect.CommunityEvent.Application.Features.Notices.Commands.DispatchNoticeDelivery;
using BizConnect.Tenancy;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
/// <summary>Schedules association notice delivery and reminders; each step runs through MediatR in its own scope.</summary>
public sealed class NoticeDeliveryWorker(IServiceScopeFactory scopes, IConfiguration config, TenantWorkScopes tenants, ILogger<NoticeDeliveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(config["NotificationInApp:BaseUrl"]) && !config.GetValue("NotificationBroker:Enabled", false))
            return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    for (var i = 0; i < 20; i++)
                    {
                        using var scope = scopes.CreateScope();
                        if (!await scope.ServiceProvider.GetRequiredService<ISender>().Send(new DispatchNoticeDeliveryCommand(), ct))
                            break;
                    }
                }, () => logger.LogWarning("Notice delivery cycle failed for one association; pending delivery remains durable."), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                logger.LogWarning("Notice delivery cycle failed; pending delivery remains durable.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
