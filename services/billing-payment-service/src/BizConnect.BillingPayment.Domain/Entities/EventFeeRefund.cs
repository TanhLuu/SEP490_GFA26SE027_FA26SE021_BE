using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

/// <summary>
/// The association's own statement that it paid an event fee back outside BizConnect after cancelling the event.
/// BizConnect moves no money and cannot verify the transfer; the invoice and its receipt stay as collected.
/// A revoked statement is kept as history; at most one confirmed statement exists per invoice.
/// </summary>
public sealed class EventFeeRefund
{
    public Guid EventFeeRefundId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid TenantId { get; set; }
    /// <summary>The registration the invoice was issued for (Community's event registration id).</summary>
    public Guid RegistrationId { get; set; }
    /// <summary>Always the amount collected on the invoice; partial refunds are not recorded.</summary>
    public decimal Amount { get; set; }
    public DateOnly RefundedOn { get; set; }
    public string? Note { get; set; }
    public ExternalRefundStatus Status { get; set; }
    public Guid ConfirmedBy { get; set; }
    public DateTimeOffset ConfirmedAt { get; set; }
    public Guid? RevokedBy { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? RevokeReason { get; set; }
}
