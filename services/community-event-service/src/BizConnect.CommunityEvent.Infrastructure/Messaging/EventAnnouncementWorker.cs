using BizConnect.CommunityEvent.Domain.Enums;
using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;
using BizConnect.CommunityEvent.Infrastructure.External;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchEventAnnouncement;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
public sealed class EventAnnouncementWorker(IServiceScopeFactory scopes, IConfiguration configuration, TenantWorkScopes tenants, ILogger<EventAnnouncementWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Runs only when the Community → Notification producer edge is configured.
        if (string.IsNullOrWhiteSpace(configuration["NotificationInApp:BaseUrl"]) && !configuration.GetValue("NotificationBroker:Enabled", false))
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    for (var i = 0; i < 20; i++)
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        if (!await scope.ServiceProvider.GetRequiredService<ISender>().Send(new DispatchEventAnnouncementCommand(), stoppingToken))
                            break;
                    }
                }, () => logger.LogWarning("Event announcement cycle failed for one association; durable outbox delivery will retry."), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Event announcement cycle failed; durable outbox delivery will retry.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
