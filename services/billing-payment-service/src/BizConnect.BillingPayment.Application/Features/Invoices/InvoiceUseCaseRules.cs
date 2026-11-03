using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.Invoices;
public static class InvoiceUseCaseRules
{
    public static InvoiceResultV1 View(Invoice invoice) => new(invoice.InvoiceId, invoice.InvoiceNumber, invoice.TenantId, invoice.SourceType, invoice.SourceId, invoice.PayerType, invoice.PayerId, invoice.PayeeType, invoice.PayeeId, invoice.Subtotal, invoice.TotalAmount, invoice.PaidAmount, invoice.Status, invoice.IssuedAt, invoice.DueAt, invoice.Version, invoice.DiscountAmount, invoice.DiscountDescription, invoice.PaidAt);
    public static string MembershipDescription(Guid package) => $"Membership Fee for package {package:D}";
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
