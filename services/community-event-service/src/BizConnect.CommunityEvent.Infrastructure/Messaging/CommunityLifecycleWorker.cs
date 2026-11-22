using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceCommunityLifecycle;
using BizConnect.CommunityEvent.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;
using BizConnect.CommunityEvent.Infrastructure.External;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchLifecycleNotice;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
public sealed class CommunityLifecycleWorker(IServiceScopeFactory scopes, IConfiguration config, TenantWorkScopes tenants, ILogger<CommunityLifecycleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ISender>().Send(new AdvanceCommunityLifecycleCommand(), ct);
                    if (!string.IsNullOrWhiteSpace(config["NotificationInApp:BaseUrl"]) || config.GetValue("NotificationBroker:Enabled", false))
                        for (var i = 0; i < 20; i++)
                        {
                            await using var delivery = scopes.CreateAsyncScope();
                            if (!await delivery.ServiceProvider.GetRequiredService<ISender>().Send(new DispatchLifecycleNoticeCommand(), ct))
                                break;
                        }
                }, () => logger.LogWarning("Community lifecycle cycle failed for one association; payment holds and notifications will retry safely."), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                logger.LogWarning("Community lifecycle cycle failed; payment holds and notifications will retry safely.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(15), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
