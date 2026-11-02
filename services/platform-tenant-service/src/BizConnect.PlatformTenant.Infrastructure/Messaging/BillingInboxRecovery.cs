using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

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
            catch (Exception error)when (error is JsonException or ApplicationValidationException or ConflictException)
            {
                await db.InboxMessages.Where(x => x.EventId == row.EventId && x.Status == InboxMessageStatus.FAILED).ExecuteUpdateAsync(s => s.SetProperty(x => x.RetryCount, 8).SetProperty(x => x.LastError, "BILLING_EVENT_REQUIRES_REVIEW"), ct);
            }
        }
    }
}
