using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Invoices;

public sealed record MembershipFeeInvoiceIssuedV1(Guid InvoiceId, string InvoiceNumber, Guid MembershipFeeObligationId, Guid TenantId,
    Guid CompanyId, string Currency, decimal TotalAmount, InvoiceStatus Status, DateTimeOffset IssuedAt, DateTimeOffset? DueAt);
public sealed record InvoiceStatusChangedV1(Guid InvoiceId, InvoiceSourceType SourceType, Guid SourceId, Guid TenantId, PayerType PayerType,
    Guid PayerId, PayeeType PayeeType, Guid? PayeeId, InvoiceStatus FromStatus, InvoiceStatus ToStatus, DateTimeOffset OccurredAt);

public static class InvoiceEvents
{
    public const string MembershipIssued = "billing.membership_fee.invoice_issued.v1";
    public const string StatusChanged = "billing.invoice.status_changed.v1";
    private static readonly JsonSerializerOptions Options = CreateOptions();
    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)); return options;
    }
    private static OutboxMessage Message<T>(Invoice invoice, string type, T payload, DateTimeOffset at) =>
        new() { EventId = Guid.NewGuid(), EventType = type, AggregateType = "Invoice", AggregateId = invoice.InvoiceId,
            PayloadVersion = 1, Payload = JsonSerializer.Serialize(payload, Options), OccurredAt = at,
            Status = OutboxStatus.PENDING, RetryCount = 0 };
    public static OutboxMessage Issued(Invoice invoice) => Message(invoice, MembershipIssued,
        new MembershipFeeInvoiceIssuedV1(invoice.InvoiceId, invoice.InvoiceNumber, invoice.SourceId, invoice.TenantId,
            invoice.PayerId, invoice.Currency, invoice.TotalAmount, invoice.Status, invoice.IssuedAt!.Value, invoice.DueAt), invoice.IssuedAt!.Value);
    public static OutboxMessage Changed(Invoice invoice, InvoiceStatusHistory history) => Message(invoice, StatusChanged,
        new InvoiceStatusChangedV1(invoice.InvoiceId, invoice.SourceType, invoice.SourceId, invoice.TenantId, invoice.PayerType,
            invoice.PayerId, invoice.PayeeType, invoice.PayeeId, history.FromStatus!.Value, history.ToStatus, history.ChangedAt), history.ChangedAt);
}
