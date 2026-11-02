using BizConnect.CommunityEvent.Domain.Enums;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;
using BizConnect.CommunityEvent.Infrastructure.External;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.DispatchEventFee;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.SettleEventFees;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
public sealed class EventFeeWorker(IServiceScopeFactory scopes, IConfiguration configuration, TenantWorkScopes tenants, ILogger<EventFeeWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Runs only when the Community → Billing event-fee edge is configured.
        if (string.IsNullOrWhiteSpace(configuration["BillingEventFee:BaseUrl"]))
            return;
        var cycle = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var settle = cycle++ % 4 == 0;
                await tenants.ForEachAsync(async _ =>
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                    for (var i = 0; i < 20 && await sender.Send(new DispatchEventFeeCommand(), stoppingToken); i++)
                    {
                    }

                    if (settle)
                        await sender.Send(new SettleEventFeesCommand(50), stoppingToken);
                }, () => logger.LogWarning("Event fee cycle failed for one association; the outbox and pending registrations are retried."), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Event fee cycle failed; the outbox and pending registrations are retried.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
