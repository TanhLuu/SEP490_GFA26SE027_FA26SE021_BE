using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Policies;

public sealed class InvoicePolicyException(string code, bool conflict = false) : Exception(code)
{
    public string Code { get; } = code;
    public bool IsConflict { get; } = conflict;
}
public sealed record InvoiceParties(Guid TenantId, PayerType PayerType, Guid PayerId, PayeeType PayeeType, Guid? PayeeId);
public sealed record InvoiceDraft(Invoice Invoice, InvoiceStatusHistory InitialHistory);
/// <summary>A promotion taken off the whole invoice; the payer pays Subtotal - Amount, which must stay above zero.</summary>
public sealed record InvoiceDiscount(decimal Amount, string Description, Guid SourceId);

public static class InvoiceRules
{
    private const decimal MaxMoney = 9999999999999999.99m;
    private static void Require(bool valid, string code, bool conflict = false)
    { if (!valid) throw new InvoicePolicyException(code, conflict); }

    // PostgreSQL TIMESTAMPTZ stores microseconds. Normalize before write AND retry comparison.
    public static DateTimeOffset Utc(DateTimeOffset value) => new(value.UtcTicks - value.UtcTicks % 10, TimeSpan.Zero);
    public static void Parties(InvoiceSourceType source, InvoiceParties parties)
    {
        Require(Enum.IsDefined(source) && parties.TenantId != Guid.Empty && parties.PayerId != Guid.Empty, "INVALID_INVOICE_IDENTITY");
        var valid = source == InvoiceSourceType.PLATFORM_SUBSCRIPTION
            ? parties.PayerType == PayerType.TENANT && parties.PayerId == parties.TenantId && parties.PayeeType == PayeeType.PLATFORM && parties.PayeeId is null
            : parties.PayerType == PayerType.COMPANY && parties.PayeeType == PayeeType.TENANT && parties.PayeeId == parties.TenantId;
        Require(valid, "INVALID_INVOICE_PARTIES");
    }
    public static InvoiceDraft CreateDraft(InvoiceSourceType source, Guid sourceId, InvoiceParties parties,
        string description, decimal amount, string priceSourceType, Guid? priceSourceId, DateTimeOffset? dueAt, DateTimeOffset now, ActorType actor, Guid? actorId,
        InvoiceDiscount? discount = null)
    {
        Parties(source, parties); Require(sourceId != Guid.Empty && now != default, "INVALID_INVOICE_IDENTITY");
        Require(dueAt is null || dueAt != default, "INVALID_DUE_AT");
        Actor(actor, actorId);
        var id = Guid.NewGuid(); var time = Utc(now);
        var invoice = new Invoice
        {
            Description = description, Subtotal = amount, PriceSourceType = priceSourceType, PriceSourceId = priceSourceId,
            InvoiceId = id, TenantId = parties.TenantId, PayerType = parties.PayerType, PayerId = parties.PayerId,
            PayeeType = parties.PayeeType, PayeeId = parties.PayeeId, SourceType = source, SourceId = sourceId,
            InvoiceNumber = $"INV-{time:yyyyMMdd}-{id:N}", Status = InvoiceStatus.DRAFT,
            DueAt = dueAt is null ? null : Utc(dueAt.Value), CreatedAt = time, UpdatedAt = time, PaidAmount = 0, Version = 0
        };
        if (discount is not null)
        {
            Require(discount.Amount > 0 && discount.Amount <= MaxMoney && decimal.Round(discount.Amount, 2) == discount.Amount &&
                !string.IsNullOrWhiteSpace(discount.Description) && discount.Description.Length <= 200 && discount.SourceId != Guid.Empty,
                "INVALID_INVOICE_DISCOUNT");
            invoice.DiscountAmount = discount.Amount; invoice.DiscountDescription = discount.Description; invoice.DiscountSourceId = discount.SourceId;
        }
        invoice.TotalAmount = amount - invoice.DiscountAmount;
        ValidateSnapshot(invoice);
        return new(invoice, History(invoice, null, InvoiceStatus.DRAFT, actor, actorId, "Invoice created", time));
    }
    private static void ValidateSnapshot(Invoice invoice)
    {
        Require(!string.IsNullOrWhiteSpace(invoice.Description) && invoice.Description.Length <= 200, "INVALID_INVOICE_DESCRIPTION");
        Require(!string.IsNullOrWhiteSpace(invoice.PriceSourceType) && invoice.PriceSourceType.Length <= 50 && invoice.PriceSourceId != Guid.Empty, "INVALID_PRICE_SOURCE");
        Require(invoice.Subtotal > 0 && invoice.Subtotal <= MaxMoney && decimal.Round(invoice.Subtotal, 2) == invoice.Subtotal, "INVALID_INVOICE_PRICE");
        Require(invoice.DiscountAmount >= 0 && invoice.DiscountAmount < invoice.Subtotal, "INVALID_INVOICE_DISCOUNT");
        Require(invoice.TotalAmount == invoice.Subtotal - invoice.DiscountAmount, "INVOICE_TOTAL_INVARIANT_VIOLATION", true);
    }
    public static void ValidateDraftForIssue(Invoice invoice)
    {
        Require(invoice.Status == InvoiceStatus.DRAFT, "INVALID_INVOICE_TRANSITION", true);
        ValidateSnapshot(invoice);
    }
    private static void Actor(ActorType actor, Guid? id) =>
        Require(actor == ActorType.SYSTEM && id is null || actor == ActorType.ACCOUNT && id is not null && id != Guid.Empty, "INVALID_INVOICE_ACTOR");
    public static InvoiceStatusHistory Transition(Invoice invoice, InvoiceStatus target, long expectedVersion,
        DateTimeOffset now, ActorType actor, Guid? actorId, string? reason)
    {
        Require(expectedVersion >= 0 && expectedVersion == invoice.Version, "INVOICE_VERSION_CONFLICT", true);
        Actor(actor, actorId); Require(reason is null || reason.Length <= 500, "INVALID_HISTORY_REASON");
        var from = invoice.Status; var time = Utc(now);
        var valid = target switch
        {
            InvoiceStatus.ISSUED => from == InvoiceStatus.DRAFT && invoice.PaidAmount == 0,
            InvoiceStatus.VOID => (from is InvoiceStatus.DRAFT or InvoiceStatus.ISSUED) && invoice.PaidAmount == 0,
            _ => false
        };
        Require(valid, "INVALID_INVOICE_TRANSITION", true);
        if (target == InvoiceStatus.ISSUED)
        {
            Parties(invoice.SourceType, new(invoice.TenantId, invoice.PayerType, invoice.PayerId, invoice.PayeeType, invoice.PayeeId));
            invoice.IssuedAt = time;
        }
        invoice.Status = target; invoice.UpdatedAt = time;
        return History(invoice, from, target, actor, actorId, reason, time);
    }
    private static InvoiceStatusHistory History(Invoice invoice, InvoiceStatus? from, InvoiceStatus to, ActorType actor, Guid? actorId, string? reason, DateTimeOffset time) =>
        new() { InvoiceStatusHistoryId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, FromStatus = from, ToStatus = to,
            ChangedByType = actor, ChangedById = actorId, Reason = reason, ChangedAt = time };
}
