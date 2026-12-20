using Microsoft.EntityFrameworkCore;

using BizConnect.PlatformTenant.Application.Common;

using System.Text.Json;

using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;

using Microsoft.Extensions.DependencyInjection;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
public sealed class BillingInboxRecovery(PlatformTenantDbContext db, IServiceScopeFactory scopes, TimeProvider clock) : IBillingInboxRecovery
{
    public async Task RecoverAsync(CancellationToken ct)
    {
        var rows = await db.InboxMessages.AsNoTracking().Where(x => x.EventType == BillingInvoiceEnvelope.Type && x.ProducerService == "billing-payment-service" && x.Status == InboxMessageStatus.FAILED && x.RetryCount < 8).OrderBy(x => x.ReceivedAt).Take(50).ToArrayAsync(ct);
        foreach (var row in rows)
        {
            try
            {
                using var metadata = JsonDocument.Parse(row.LastError ?? "{}");
                if (!metadata.RootElement.TryGetProperty("nextAttemptAt", out var next) || !next.TryGetDateTimeOffset(out var at) || at > clock.GetUtcNow())
                    continue;
                var envelope = JsonSerializer.Deserialize<BillingInvoiceEnvelope>(row.Payload, BillingInvoiceEnvelope.Json)!;
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox.ProcessBillingInboxCommand(JsonSerializer.Serialize(envelope, BillingInvoiceEnvelope.Json)), ct);
            }
            catch (Exception error)when (BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox.ProcessBillingInboxCommandHandler.IsPermanent(error))
            {
                await db.InboxMessages.Where(x => x.EventId == row.EventId && x.Status == InboxMessageStatus.FAILED).ExecuteUpdateAsync(s => s.SetProperty(x => x.RetryCount, 8).SetProperty(x => x.LastError, "BILLING_EVENT_REQUIRES_REVIEW"), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // The retry itself could not be recorded: count the attempt and push the next one back, so one failing
                // event neither stops the others in this pass nor is retried without limit.
                var attempt = row.RetryCount + 1;
                var next = JsonSerializer.Serialize(new { code = "BILLING_EVENT_DEFERRED", nextAttemptAt = clock.GetUtcNow().AddSeconds(Math.Min(300, 2 * Math.Pow(2, Math.Min(attempt, 8)))) });
                try
                {
                    await db.InboxMessages.Where(x => x.EventId == row.EventId && x.Status == InboxMessageStatus.FAILED && x.RetryCount == row.RetryCount)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.RetryCount, attempt).SetProperty(x => x.LastError, next), ct);
                }
                catch (Exception failure)when (failure is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    return; // The database is unavailable: the next pass tries again.
                }
            }
        }
    }
}
