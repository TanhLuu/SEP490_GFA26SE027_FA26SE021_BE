using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.BillingPayment.Infrastructure.Messaging;
public sealed class PaymentSynchronizationWorker(IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider clock, ILogger<PaymentSynchronizationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuration.GetValue("Payments:Synchronization:Enabled", true))
            return;
        var interval = TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Payments:Synchronization:IntervalSeconds", 30), 15, 300));
        var closedInterval = TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Payments:Synchronization:ClosedIntervalSeconds", 300), 60, 86400));
        var batch = Math.Clamp(configuration.GetValue("Payments:Synchronization:BatchSize", 20), 2, 50);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var now = clock.GetUtcNow();
                var ids = await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.ListDuePaymentSynchronizations.ListDuePaymentSynchronizationsQuery(now - interval, now - closedInterval, batch), ct);
                foreach (var id in ids)
                {
                    try
                    {
                        await using var item = scopes.CreateAsyncScope();
                        await item.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSynchronizeKnown.PaymentSynchronizeKnownCommand(id), ct);
                    }
                    catch (OperationCanceledException)when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (BillingException error)
                    {
                        logger.LogWarning("PayOS synchronization {IntentId} deferred: {Code}", id, error.Code);
                    }
                    catch (Exception)
                    {
                        logger.LogWarning("PayOS synchronization {IntentId} deferred.", id);
                    }
                }
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("PayOS synchronization cycle deferred.");
            }

            try
            {
                await Task.Delay(interval, clock, ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
