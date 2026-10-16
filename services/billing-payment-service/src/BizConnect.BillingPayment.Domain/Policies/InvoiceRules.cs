using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Policies;

public sealed class InvoicePolicyException(string code, bool conflict = false) : Exception(code)
{
    public string Code { get; } = code;
    public bool IsConflict { get; } = conflict;
}
public sealed record InvoiceParties(Guid TenantId, PayerType PayerType, Guid PayerId, PayeeType PayeeType, Guid? PayeeId);
public sealed record DraftLine(string Description, decimal Quantity, decimal UnitPrice, string SourceType, Guid? SourceId);
public sealed record InvoiceDraft(Invoice Invoice, IReadOnlyList<InvoiceLine> Lines, InvoiceStatusHistory InitialHistory);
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
    public static decimal LineAmount(decimal quantity, decimal unitPrice)
    {
        Require(quantity > 0 && quantity <= 99999999999999.9999m && decimal.Round(quantity, 4) == quantity, "INVALID_LINE_QUANTITY");
        Require(unitPrice >= 0 && unitPrice <= MaxMoney && decimal.Round(unitPrice, 2) == unitPrice, "INVALID_LINE_UNIT_PRICE");
        decimal amount;
        try { amount = checked(quantity * unitPrice); }
        catch (OverflowException) { throw new InvoicePolicyException("INVALID_LINE_AMOUNT"); }
        Require(amount <= MaxMoney && decimal.Round(amount, 2) == amount, "INVALID_LINE_AMOUNT");
        return amount;
    }
    public static InvoiceDraft CreateDraft(InvoiceSourceType source, Guid sourceId, InvoiceParties parties,
        IReadOnlyList<DraftLine> input, DateTimeOffset? dueAt, DateTimeOffset now, ActorType actor, Guid? actorId,
        InvoiceDiscount? discount = null)
    {
        Parties(source, parties); Require(sourceId != Guid.Empty && now != default, "INVALID_INVOICE_IDENTITY");
        Require(input.Count is > 0 and <= 100, "INVALID_INVOICE_LINES");
        Require(dueAt is null || dueAt != default, "INVALID_DUE_AT");
        Actor(actor, actorId);
        var id = Guid.NewGuid(); var time = Utc(now);
        var invoice = new Invoice
        {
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
        var lines = input.Select(line =>
        {
            Require(!string.IsNullOrWhiteSpace(line.Description) && line.Description.Length <= 500 &&
                !string.IsNullOrWhiteSpace(line.SourceType) && line.SourceType.Length <= 50 && line.SourceId != Guid.Empty, "INVALID_LINE_SNAPSHOT");
            return new InvoiceLine { InvoiceLineId = Guid.NewGuid(), InvoiceId = id, DescriptionSnapshot = line.Description,
                Quantity = line.Quantity, UnitPrice = line.UnitPrice, Amount = LineAmount(line.Quantity, line.UnitPrice),
                SourceType = line.SourceType, SourceId = line.SourceId };
        }).ToArray();
        SetDraftTotals(invoice, lines);
        return new(invoice, lines, History(invoice, null, InvoiceStatus.DRAFT, actor, actorId, "Invoice created", time));
    }
    public static void SetDraftTotals(Invoice invoice, IReadOnlyList<InvoiceLine> lines)
    {
        Require(invoice.Status == InvoiceStatus.DRAFT, "ISSUED_FINANCIAL_SNAPSHOT_IMMUTABLE", true);
        ValidateLines(invoice, lines);
        decimal total;
        try { total = lines.Sum(line => line.Amount); }
        catch (OverflowException) { throw new InvoicePolicyException("INVALID_INVOICE_TOTAL"); }
        Require(total <= MaxMoney, "INVALID_INVOICE_TOTAL");
        // A discount never makes the invoice free or negative: payment providers need a positive amount.
        Require(invoice.DiscountAmount >= 0 && (invoice.DiscountAmount == 0 || invoice.DiscountAmount < total), "INVALID_INVOICE_DISCOUNT");
        invoice.Subtotal = total; invoice.TotalAmount = total - invoice.DiscountAmount;
    }
    public static void ValidateLines(Invoice invoice, IReadOnlyList<InvoiceLine> lines)
    {
        Require(lines.Count is > 0 and <= 100, "INVALID_INVOICE_LINES");
        Require(lines.All(line => line.InvoiceId == invoice.InvoiceId && line.Amount == LineAmount(line.Quantity, line.UnitPrice)), "INVALID_LINE_AMOUNT");
    }
    public static void ValidateDraftForIssue(Invoice invoice, IReadOnlyList<InvoiceLine> lines)
    {
        Require(invoice.Status == InvoiceStatus.DRAFT, "INVALID_INVOICE_TRANSITION", true);
        ValidateLines(invoice, lines);
        decimal total;
        try { total = lines.Sum(line => line.Amount); }
        catch (OverflowException) { throw new InvoicePolicyException("INVALID_INVOICE_TOTAL"); }
        Require(total <= MaxMoney && invoice.Subtotal == total && invoice.TotalAmount == total - invoice.DiscountAmount,
            "INVOICE_TOTAL_INVARIANT_VIOLATION", true);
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
