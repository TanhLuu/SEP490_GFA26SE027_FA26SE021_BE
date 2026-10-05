using System.Diagnostics.Metrics;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Delivery;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.BillingPayment.Infrastructure.Delivery;
public sealed class BillingDeliveryWorker(string lane, IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock,
    ILogger<BillingDeliveryWorker> logger) : BackgroundService
{
    private static readonly Meter Meter = new("BizConnect.BillingPayment.Delivery");
    private static readonly Counter<long> Completed = Meter.CreateCounter<long>("billing.worker.completed");
    private static readonly Counter<long> Failed = Meter.CreateCounter<long>("billing.worker.failed");
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Billing worker registered. Lane={Lane}; disabled unless explicitly configured.", lane);
        while (!stoppingToken.IsCancellationRequested)
        {
            var poll = 5;
            try
            {
                var section = config.GetSection("Workers:" + lane);
                var enabledText = section["Enabled"];
                BillingActor.Require(enabledText is null || bool.TryParse(enabledText, out _), 400, "INVALID_WORKER_CONFIGURATION");
                if (bool.TryParse(enabledText, out var enabled) && enabled)
                {
                    poll = Number(section["PollSeconds"], 5, 1, 300);
                    await RunOnceAsync(section, stoppingToken);
                    Completed.Add(1, new KeyValuePair<string, object?>("lane", lane));
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e)
            {
                Failed.Add(1, new KeyValuePair<string, object?>("lane", lane));
                var category = e is BillingException b ? SafeCode(b.Code) : "WORKER_DEPENDENCY_FAILURE";
                // No raw exceptions, connection strings, JWTs, provider payloads or secrets.
                logger.LogWarning("Billing worker deferred. Lane={Lane}, Category={Category}", lane, category);
            }
            try { await Task.Delay(TimeSpan.FromSeconds(poll), clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
    public async Task RunOnceAsync(IConfiguration section, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var batch = Number(section["BatchSize"], 20, 1, 100);
        if (lane == "Outbox")
        {
            var count = await scope.ServiceProvider.GetRequiredService<OutboxPublisher>().RunAsync(batch,
                new RetrySettings(Number(section["MaxAttempts"], 8, 1, 30), Number(section["RetryBaseSeconds"], 2, 1, 60),
                    Number(section["RetryMaxSeconds"], 300, 1, 3600)), Number(section["PublishTimeoutSeconds"], 15, 1, 60), ct);
            logger.LogInformation("Outbox poll completed. Attempted={Attempted}", count);
        }
        else if (lane == "Reminder")
        {
            var count = await scope.ServiceProvider.GetRequiredService<IReminderProcessor>().RunAsync(batch, ct);
            logger.LogInformation("Reminder poll completed. Enqueued={Enqueued}", count);
        }
        else if (lane == "Reconciliation")
        {
            // No approved business cadence defaults: explicit interval/lookback are mandatory when enabled.
            var ran = await scope.ServiceProvider.GetRequiredService<IReconciliationScheduler>().RunAsync(
                Number(section["IntervalSeconds"], 0, 60, 86400), Number(section["LookbackSeconds"], 0, 60, 31 * 86400), ct);
            logger.LogInformation("Scheduled reconciliation evaluated. LockAcquired={LockAcquired}", ran);
        }
        else throw new BillingException(400, "INVALID_WORKER_LANE");
    }
    private static int Number(string? text, int fallback, int min, int max)
    {
        var n = text is null ? fallback : int.TryParse(text, out var parsed) ? parsed : 0;
        BillingActor.Require(n >= min && n <= max, 400, "INVALID_WORKER_CONFIGURATION"); return n;
    }
    private static string SafeCode(string code) => code is "BROKER_TRANSPORT_NOT_CONFIGURED" or "INVALID_WORKER_CONFIGURATION" or
        "INVALID_RECONCILIATION_SCHEDULE" or "MOMO_SECRETS_NOT_CONFIGURED" ? code : "WORKER_OPERATION_FAILED";
}
