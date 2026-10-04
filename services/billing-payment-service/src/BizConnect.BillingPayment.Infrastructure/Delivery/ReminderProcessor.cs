using System.Data;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Configuration;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Delivery;
public sealed class ReminderProcessor(BillingPaymentDbContext db, TimeProvider clock) : IReminderProcessor
{
    public async Task<int> RunAsync(int batchSize, CancellationToken ct)
    {
        BillingActor.Require(batchSize is >= 1 and <= 100, 400, "INVALID_REMINDER_CONFIGURATION");
        db.ChangeTracker.Clear();
        return await BillingTransactions.RunAsync(db, "billing-reminder-schedule", async () =>
        {
            var now = clock.GetUtcNow();
            // No approved cadence: one occurrence anchored to existing due_at, never daily forever.
            var overdue = await db.Invoices.AsNoTracking().Where(x => (x.Status == InvoiceStatus.ISSUED || x.Status == InvoiceStatus.OVERDUE ||
                x.Status == InvoiceStatus.PARTIALLY_PAID) && x.TotalAmount > x.PaidAmount && x.DueAt <= now &&
                !db.PaymentReminders.Any(r => r.InvoiceId == x.InvoiceId && r.ReminderType == ReminderType.OVERDUE && r.ScheduledAt == x.DueAt))
                .OrderBy(x => x.DueAt).ThenBy(x => x.InvoiceId).Take(batchSize).ToListAsync(ct);
            foreach (var invoice in overdue) db.Add(new PaymentReminder { PaymentReminderId = DeliveryRules.OverdueId(invoice),
                InvoiceId = invoice.InvoiceId, ReminderType = ReminderType.OVERDUE, ScheduledAt = invoice.DueAt!.Value, Status = ReminderStatus.SCHEDULED });
            await db.SaveChangesAsync(ct);
            var reminders = await db.PaymentReminders.Where(x => x.Status == ReminderStatus.SCHEDULED && x.ScheduledAt <= now)
                .OrderBy(x => x.ScheduledAt).ThenBy(x => x.PaymentReminderId).Take(batchSize).ToListAsync(ct);
            var count = 0;
            foreach (var reminder in reminders)
            {
                // Share invoice lock with settlement/refund: the outstanding snapshot and enqueue commit atomically.
                await BillingTransactions.LockAsync(db, "billing-invoice:" + reminder.InvoiceId.ToString("D"), ct);
                var invoice = await db.Invoices.SingleAsync(x => x.InvoiceId == reminder.InvoiceId, ct);
                if (!DeliveryRules.ReminderEligible(invoice, reminder, now)) { reminder.Status = ReminderStatus.CANCELLED; continue; }
                var eventId = DeliveryRules.Id("reminder-event:" + reminder.PaymentReminderId.ToString("D"));
                if (!await db.OutboxMessages.AnyAsync(x => x.EventId == eventId, ct))
                    db.Add(new OutboxMessage { EventId = eventId, EventType = DeliveryRules.ReminderDue, AggregateType = "PaymentReminder",
                        AggregateId = reminder.PaymentReminderId, PayloadVersion = 1, OccurredAt = now, Status = OutboxStatus.PENDING,
                        Payload = JsonSerializer.Serialize(new { paymentReminderId = reminder.PaymentReminderId, invoiceId = invoice.InvoiceId,
                            tenantId = invoice.TenantId, payerType = invoice.PayerType.ToString(), payerId = invoice.PayerId,
                            sourceType = invoice.SourceType.ToString(), invoiceNumber = invoice.InvoiceNumber, currency = invoice.Currency,
                            remainingAmount = invoice.TotalAmount - invoice.PaidAmount, dueAt = invoice.DueAt,
                            reminderType = reminder.ReminderType.ToString() }, IntegrationEnvelope.Json) });
                // TRIGGERED means a logical reminder was enqueued, NOT external email/SMS delivered.
                reminder.Status = ReminderStatus.TRIGGERED; reminder.TriggeredAt = now; count++;
            }
            await db.SaveChangesAsync(ct); return count;
        }, ct);
    }
}
