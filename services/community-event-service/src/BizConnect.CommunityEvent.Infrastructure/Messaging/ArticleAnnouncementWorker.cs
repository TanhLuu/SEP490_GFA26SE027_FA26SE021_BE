using BizConnect.CommunityEvent.Domain.Enums;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Domain.Integration;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;
using BizConnect.CommunityEvent.Infrastructure.External;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchArticleAnnouncement;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
public sealed class ArticleAnnouncementWorker(IServiceScopeFactory scopes, IConfiguration config, TenantWorkScopes tenants, ILogger<ArticleAnnouncementWorker> logger) : BackgroundService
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
                        if (!await scope.ServiceProvider.GetRequiredService<ISender>().Send(new DispatchArticleAnnouncementCommand(), ct))
                            break;
                    }
                }, () => logger.LogWarning("Article notification cycle failed for one association; pending delivery remains durable."), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                logger.LogWarning("Article notification cycle failed; pending delivery remains durable.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
