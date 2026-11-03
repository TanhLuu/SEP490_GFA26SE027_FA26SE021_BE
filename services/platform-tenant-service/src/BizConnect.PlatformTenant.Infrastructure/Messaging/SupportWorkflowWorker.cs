using MediatR;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications.Commands.DispatchSupportNotice;

using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CleanupSupportAttachments;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;

public sealed class SupportWorkflowWorker(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock, ILogger<SupportWorkflowWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("SupportWorkflow:Enabled", true))
            return;
        var nextScan = DateTimeOffset.MinValue;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                if (clock.GetUtcNow() >= nextScan)
                {
                    await sender.Send(new CleanupSupportAttachmentsCommand(clock.GetUtcNow()), ct);
                    nextScan = clock.GetUtcNow().AddMinutes(5);
                }

                await sender.Send(new DispatchSupportNoticeCommand(), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                log.LogWarning("Support workflow cycle failed; committed notices remain available for retry.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
