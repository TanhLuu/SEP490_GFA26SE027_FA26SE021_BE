using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.EnforceAssociationDocuments;
namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
/// <summary>
/// Asks active associations for the platform's required legal documents they lack and suspends those past the
/// deadline. A type the Super Admin makes required is picked up within one short cycle; one association failing (for
/// example the catalog being unreachable) never stops the others.
/// </summary>
public sealed class AssociationDocumentEnforcementWorker(IServiceScopeFactory scopes, ILogger<AssociationDocumentEnforcementWorker> logger) : BackgroundService
{
    private static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(1), Cycle = TimeSpan.FromMinutes(2);
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstRun, stoppingToken);
        }
        catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                Guid[] tenants;
                await using (var scope = scopes.CreateAsyncScope())
                    tenants = await scope.ServiceProvider.GetRequiredService<IAssociationEnforcementTargets>().EnforceableTenantIdsAsync(stoppingToken);
                foreach (var tenantId in tenants)
                {
                    // One scope per association: a failure never leaves tracked state for the next one.
                    await using var scope = scopes.CreateAsyncScope();
                    try
                    {
                        var result = await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new EnforceAssociationDocumentsCommand(tenantId), stoppingToken);
                        if (result != AssociationDocumentEnforcement.None)
                            logger.LogInformation("Required legal documents enforced. TenantId={TenantId} Result={Result}", tenantId, result);
                    }
                    catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        logger.LogWarning("Required legal document check deferred. TenantId={TenantId}", tenantId);
                    }
                }
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Required legal document enforcement unavailable; next cycle retries.");
            }

            try
            {
                await Task.Delay(Cycle, stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
