using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

// External Tenant/payer/payee/source UUIDs deliberately have no cross-database foreign keys.
public sealed class Invoice
{
    public Guid InvoiceId { get; set; }
    public Guid TenantId { get; set; }
    public PayerType PayerType { get; set; }
    public Guid PayerId { get; set; }
    public PayeeType PayeeType { get; set; }
    public Guid? PayeeId { get; set; }
    public InvoiceSourceType SourceType { get; set; }
    public Guid SourceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public InvoiceStatus Status { get; set; }
    public DateTimeOffset? IssuedAt { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}