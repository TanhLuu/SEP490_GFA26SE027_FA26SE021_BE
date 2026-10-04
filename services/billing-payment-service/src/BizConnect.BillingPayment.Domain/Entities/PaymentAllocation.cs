using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class PaymentAllocation
{
    public Guid PaymentAllocationId { get; set; }
    public Guid PaymentTransactionId { get; set; }
    public Guid InvoiceId { get; set; }
    public decimal AllocatedAmount { get; set; }
    public DateTimeOffset AllocatedAt { get; set; }
}