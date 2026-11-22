using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.Invoices;
public static class InvoiceUseCaseRules
{
    public static InvoiceResultV1 View(Invoice invoice) => new(invoice.InvoiceId, invoice.InvoiceNumber, invoice.TenantId, invoice.SourceType, invoice.SourceId, invoice.PayerType, invoice.PayerId, invoice.PayeeType, invoice.PayeeId, invoice.Subtotal, invoice.TotalAmount, invoice.PaidAmount, invoice.Status, invoice.IssuedAt, invoice.DueAt, invoice.Version, invoice.DiscountAmount, invoice.DiscountDescription, invoice.PaidAt, invoice.Description, invoice.PriceSourceType, invoice.PriceSourceId);
    public static string MembershipDescription(string? package, string? cycle) => Describe("Phí hội viên", package, Period(cycle));
    public static string Period(string? cycle) => cycle == "YEARLY" ? "theo năm" : "theo tháng";
    /// <summary>Line people read on the invoice, e.g. "Phí hội viên: Gói Vàng (theo năm)". The name is a snapshot from the calling service.</summary>
    public static string Describe(string label, string? name, string? detail = null)
    {
        var trimmed = name?.Trim() ?? "";
        var text = trimmed.Length == 0 ? label : $"{label}: {(trimmed.Length <= 150 ? trimmed : trimmed[..150] + "...")}";
        return detail is null ? text : $"{text} ({detail})";
    }
    public static T Policy<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (InvoicePolicyException e)
        {
            throw new BillingException(e.IsConflict ? 409 : 400, e.Code);
        }
    }
}
