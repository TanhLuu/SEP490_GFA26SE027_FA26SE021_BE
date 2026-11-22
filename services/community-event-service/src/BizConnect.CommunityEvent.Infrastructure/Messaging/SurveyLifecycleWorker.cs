using BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.CloseExpiredSurveys;
using BizConnect.CommunityEvent.Domain.Enums;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;
using BizConnect.CommunityEvent.Infrastructure.External;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements.Commands.DispatchSurveyAnnouncement;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
public sealed class SurveyLifecycleWorker(IServiceScopeFactory scopes, IConfiguration config, TenantWorkScopes tenants, ILogger<SurveyLifecycleWorker> logger) : BackgroundService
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
                    await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CloseExpiredSurveysCommand(), ct);
                    if (!string.IsNullOrWhiteSpace(config["NotificationInApp:BaseUrl"]) || config.GetValue("NotificationBroker:Enabled", false))
                        for (var i = 0; i < 20; i++)
                        {
                            await using var delivery = scopes.CreateAsyncScope();
                            if (!await delivery.ServiceProvider.GetRequiredService<ISender>().Send(new DispatchSurveyAnnouncementCommand(), ct))
                                break;
                        }
                }, () => logger.LogWarning("Survey lifecycle cycle failed for one association; pending notification delivery will retry."), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                logger.LogWarning("Survey lifecycle cycle failed; pending notification delivery will retry.");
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
