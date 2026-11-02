using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using System.Text.Json.Nodes;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Messaging;
public sealed class InboxProcessor(BillingPaymentDbContext db, IEnumerable<IIntegrationEventHandler> handlers, TimeProvider clock) : IInboxProcessor
{
    public async Task<InboxOutcome> DispatchVerifiedAsync(string verifiedProducer, IntegrationEnvelope envelope, CancellationToken ct)
    {
        envelope.Validate();
        if (verifiedProducer != envelope.ProducerService)
            return InboxOutcome.Rejected;
        var matched = handlers.Where(x => x.EventType == envelope.EventType && x.PayloadVersion == envelope.PayloadVersion && x.ProducerService == verifiedProducer).ToArray();
        if (matched.Length > 1)
            throw new Application.Common.BillingException(503, "AMBIGUOUS_INBOX_HANDLER");
        db.ChangeTracker.Clear();
        return await BillingTransactions.RunAsync(db, "billing-inbox:" + envelope.EventId.ToString("D"), async () =>
        {
            var row = await db.InboxMessages.SingleOrDefaultAsync(x => x.EventId == envelope.EventId, ct);
            var at = envelope.OccurredAt.AddTicks(-(envelope.OccurredAt.Ticks % 10)); // PostgreSQL microsecond precision.
            if (row is not null)
            {
                if (row.EventType != envelope.EventType || row.PayloadVersion != envelope.PayloadVersion || row.ProducerService != verifiedProducer || row.AggregateId != envelope.AggregateId || row.AggregateType != envelope.AggregateType || row.OccurredAt != at || (matched.Length == 1 && !JsonNode.DeepEquals(JsonNode.Parse(row.Payload), JsonNode.Parse(envelope.Payload.GetRawText()))))
                    return InboxOutcome.Conflict;
                if (row.Status == InboxStatus.PROCESSED)
                    return InboxOutcome.Duplicate;
                if (row.RetryCount >= 8)
                    return InboxOutcome.Rejected;
                if (DeliveryRules.NextAttempt(row.LastError) > clock.GetUtcNow())
                    return InboxOutcome.Retry;
            }
            else
            {
                row = new InboxMessage
                {
                    EventId = envelope.EventId,
                    EventType = envelope.EventType,
                    ProducerService = verifiedProducer,
                    AggregateId = envelope.AggregateId,
                    AggregateType = envelope.AggregateType,
                    PayloadVersion = envelope.PayloadVersion,
                    Payload = matched.Length == 1 ? envelope.Payload.GetRawText() : "{}",
                    OccurredAt = at,
                    ReceivedAt = clock.GetUtcNow(),
                    Status = InboxStatus.PENDING
                };
                db.Add(row);
                await db.SaveChangesAsync(ct);
            }

            if (matched.Length == 0)
            {
                row.Status = InboxStatus.FAILED;
                row.LastError = DeliveryRules.Failure("UNSUPPORTED_INBOX_CONTRACT", null);
                await db.SaveChangesAsync(ct);
                return InboxOutcome.Rejected;
            }

            await db.Database.CurrentTransaction!.CreateSavepointAsync("before_inbox_handler", ct);
            try
            {
                await matched[0].HandleAsync(envelope, ct);
                row.Status = InboxStatus.PROCESSED;
                row.ProcessedAt = clock.GetUtcNow();
                row.LastError = null;
                await db.SaveChangesAsync(ct);
                return InboxOutcome.Processed;
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // Roll back every local handler mutation while retaining only safe retry metadata.
                await db.Database.CurrentTransaction.RollbackToSavepointAsync("before_inbox_handler", ct);
                db.ChangeTracker.Clear();
                row = await db.InboxMessages.SingleAsync(x => x.EventId == envelope.EventId, ct);
                row.Status = InboxStatus.FAILED;
                row.RetryCount++;
                row.LastError = DeliveryRules.Failure("INBOX_HANDLER_FAILED", row.RetryCount < 8 ? new RetrySettings().Next(clock.GetUtcNow(), row.RetryCount) : null);
                await db.SaveChangesAsync(ct);
                return row.RetryCount < 8 ? InboxOutcome.Retry : InboxOutcome.Rejected;
            }
        }, ct);
    }
}
