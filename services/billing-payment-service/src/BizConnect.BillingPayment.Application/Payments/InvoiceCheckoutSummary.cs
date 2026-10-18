using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Payments;

// Payer-visible amounts only; no administrative history or merchant credentials.
public sealed record InvoiceCheckoutSummary(Guid InvoiceId, InvoiceStatus Status, decimal TotalAmount,
    decimal PaidAmount, decimal RemainingAmount, DateTimeOffset? DueAt, decimal DiscountAmount,
    string? DiscountDescription, string? InvoiceNumber = null, DateTimeOffset? IssuedAt = null);
