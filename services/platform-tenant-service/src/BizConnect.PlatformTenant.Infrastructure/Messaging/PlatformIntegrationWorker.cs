using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
public sealed class PlatformIntegrationWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<PlatformIntegrationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuration.GetValue("PlatformIntegration:Enabled", false))
            return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.RecoverProvisioning.RecoverProvisioningCommand(), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Platform integration deferred; persisted sources remain recoverable.");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }
}
