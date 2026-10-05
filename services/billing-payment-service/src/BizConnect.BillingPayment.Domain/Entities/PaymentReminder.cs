using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class PaymentReminder
{
    public Guid PaymentReminderId { get; set; }
    public Guid InvoiceId { get; set; }
    public ReminderType ReminderType { get; set; }
    public DateTimeOffset ScheduledAt { get; set; }
    public DateTimeOffset? TriggeredAt { get; set; }
    public ReminderStatus Status { get; set; }
}