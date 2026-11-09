using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
using Microsoft.Extensions.Options;

using BizConnect.PlatformTenant.Infrastructure.External;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
public sealed class InvoiceOutboxDispatcher(OutboxMessageStore repository, PlatformMachineClient billing, TimeProvider clock, IOptions<OutboxProcessorOptions> options) : IInvoiceOutboxTransport
{
    public async Task<int> DispatchDueAsync(CancellationToken ct)
    {
        var count = 0;
        for (var i = 0; i < options.Value.BatchSize; i++)
        {
            var rows = await repository.ClaimInvoiceDueAsync(clock.GetUtcNow(), 1, options.Value.MaxRetryCount, TimeSpan.FromSeconds(options.Value.LeaseSeconds), ct);
            if (rows.Count == 0)
                break;
            var row = rows[0];
            var token = row.ClaimToken!.Value;
            try
            {
                if (row.LeaseUntil <= clock.GetUtcNow().AddSeconds(15))
                    continue;
                var source = JsonSerializer.Deserialize<PlatformSubscriptionInvoiceRequested>(row.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new InvalidOperationException("Empty source.");
                if (row.PayloadVersion != 1 || source.EventId != row.EventId || source.SubscriptionId != row.AggregateId || source.TenantId == Guid.Empty || source.PlanVersionId == Guid.Empty)
                    throw new InvalidOperationException("Invalid source.");
                await billing.SendAsync("Billing", HttpMethod.Post, "api/internal/billing/platform-subscription-invoices", source.TenantId, "billing.platform-subscription.create", new { source.SubscriptionId, source.TenantId, source.PlanVersionId, source.Amount, source.BillingPeriod, source.Operation, DueAt = SubscriptionPaymentDeadline.DueAt(source), source.PlanName }, ct);
                // Invoice creation is not payment proof: do not set Subscription.BillingInvoiceId here.
                if (await repository.MarkPublishedAsync(row.EventId, token, clock.GetUtcNow(), ct))
                    count++;
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                var retry = error is OperationCanceledException || error is HttpRequestException http && (http.StatusCode is null || (int)http.StatusCode >= 500 || (int)http.StatusCode == 429);
                if (retry)
                    await repository.MarkFailedAsync(row.EventId, token, "BILLING_DEPENDENCY_UNAVAILABLE", clock.GetUtcNow(), TimeSpan.FromSeconds(Math.Min(options.Value.MaxRetryDelaySeconds, options.Value.BaseRetryDelaySeconds * Math.Pow(2, Math.Min(row.RetryCount, 20)))), ct);
                else
                    await repository.MarkTerminalFailureAsync(row.EventId, token, "BILLING_SOURCE_REJECTED", ct);
            }
        }

        return count;
    }
}
