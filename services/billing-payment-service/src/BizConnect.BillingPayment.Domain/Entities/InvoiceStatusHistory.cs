using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class InvoiceStatusHistory
{
    public Guid InvoiceStatusHistoryId { get; set; }
    public Guid InvoiceId { get; set; }
    public InvoiceStatus? FromStatus { get; set; }
    public InvoiceStatus ToStatus { get; set; }
    public string? Reason { get; set; }
    public ActorType ChangedByType { get; set; }
    public Guid? ChangedById { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}