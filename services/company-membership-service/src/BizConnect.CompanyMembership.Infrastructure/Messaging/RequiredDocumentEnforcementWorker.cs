using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
/// <summary>
/// Asks companies for the platform's required documents they lack and suspends those past the deadline. Companies are
/// platform-wide records, so one pass covers every company; saving a required type wakes a pass at once.
/// </summary>
public sealed class RequiredDocumentEnforcementWorker(IServiceScopeFactory scopes, RequiredDocumentEnforcementSignal signal, ILogger<RequiredDocumentEnforcementWorker> logger) : BackgroundService
{
    private static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(1), Cycle = TimeSpan.FromMinutes(10);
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
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new EnforceRequiredDocumentsCommand(), stoppingToken);
                if (result.Requested > 0 || result.Suspended > 0 || result.Withdrawn > 0)
                    logger.LogInformation("Required documents enforced. Requested={Requested} Suspended={Suspended} Withdrawn={Withdrawn}", result.Requested, result.Suspended, result.Withdrawn);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Required document enforcement unavailable; next cycle retries.");
            }

            try
            {
                await signal.WaitAsync(Cycle, stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
