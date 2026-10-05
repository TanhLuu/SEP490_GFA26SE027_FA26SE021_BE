using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Configuration;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Delivery;
public sealed class EventRecovery(BillingPaymentDbContext db, IBillingActor actor, IEnumerable<IIntegrationEventHandler> handlers) : IEventRecovery
{
    public async Task RetryOutboxAsync(Guid id, CancellationToken ct)
    {
        Application.Finance.FinancialRules.Reconcile(actor.Identity);
        db.ChangeTracker.Clear();
        await BillingTransactions.RunAsync(db, "billing-outbox-recovery:" + id.ToString("D"), async () =>
        {
            var rows = await db.OutboxMessages.FromSqlInterpolated($"SELECT * FROM \"OutboxMessage\" WHERE event_id={id} FOR UPDATE").ToListAsync(ct);
            var row = rows.SingleOrDefault() ?? throw new BillingException(404, "OUTBOX_NOT_FOUND");
            BillingActor.Require(row.Status == OutboxStatus.FAILED, 409, "OUTBOX_NOT_FAILED");
            IntegrationEnvelope envelope;
            try { envelope = IntegrationEnvelope.From(row); }
            catch (Exception e) when (e is System.Text.Json.JsonException or BillingException)
            { throw new BillingException(409, "INVALID_OUTBOX_CONTRACT"); }
            BillingActor.Require(DeliveryRules.SupportedOutbox(envelope.EventType, envelope.PayloadVersion), 409, "UNSUPPORTED_OUTBOX_CONTRACT");
            row.Status = OutboxStatus.PENDING; row.RetryCount = 0; row.LastError = null;
            await db.SaveChangesAsync(ct); return true;
        }, ct);
    }
    public async Task RetryInboxAsync(Guid id, CancellationToken ct)
    {
        Application.Finance.FinancialRules.Reconcile(actor.Identity);
        db.ChangeTracker.Clear();
        await BillingTransactions.RunAsync(db, "billing-inbox:" + id.ToString("D"), async () =>
        {
            var row = await db.InboxMessages.SingleOrDefaultAsync(x => x.EventId == id, ct) ?? throw new BillingException(404, "INBOX_NOT_FOUND");
            BillingActor.Require(row.Status == InboxStatus.FAILED && handlers.Count(x => x.EventType == row.EventType &&
                x.PayloadVersion == row.PayloadVersion && x.ProducerService == row.ProducerService) == 1, 409, "INBOX_NOT_RECOVERABLE");
            row.Status = InboxStatus.PENDING; row.RetryCount = 0; row.LastError = null;
            await db.SaveChangesAsync(ct); return true;
            // Original event must be redelivered by the eventual authenticated adapter; no fabricated financial command.
        }, ct);
    }
}
