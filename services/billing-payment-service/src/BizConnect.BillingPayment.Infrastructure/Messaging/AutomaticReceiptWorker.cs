using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.BillingPayment.Infrastructure.Messaging;
/// <summary>Repairs missing receipts for already verified and allocated payments; never changes payment evidence.</summary>
public sealed class AutomaticReceiptWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AutomaticReceiptWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var paused = new Dictionary<Guid, DateTimeOffset>();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = clock.GetUtcNow();
                foreach (var id in paused.Where(x => x.Value <= now).Select(x => x.Key).ToArray())
                    paused.Remove(id);
                var skip = paused.Keys.ToArray();
                BizConnect.BillingPayment.Application.Features.Receipts.AutomaticReceiptCandidate[] due;
                await using (var scope = scopes.CreateAsyncScope())
                {
                    due = await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.BillingPayment.Application.Features.Receipts.Queries.ListMissingReceipts.ListMissingReceiptsQuery(skip), stoppingToken);
                }

                foreach (var item in due)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    timeout.CancelAfter(TimeSpan.FromSeconds(10));
                    try
                    {
                        await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.BillingPayment.Application.Features.Receipts.Commands.ReceiptIssueAutomatically.ReceiptIssueAutomaticallyCommand(item.Invoice, item.Transaction), timeout.Token);
                    }
                    catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        paused[item.Transaction] = clock.GetUtcNow().AddMinutes(5);
                        logger.LogWarning("Automatic receipt deferred. TransactionId={TransactionId}", item.Transaction);
                    }
                }
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Automatic receipt scan unavailable; next cycle retries.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), clock, stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
