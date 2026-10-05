using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class Receipt
{
    public Guid ReceiptId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid PaymentTransactionId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public DateTimeOffset IssuedAt { get; set; }
    public string? ObjectKey { get; set; }
}