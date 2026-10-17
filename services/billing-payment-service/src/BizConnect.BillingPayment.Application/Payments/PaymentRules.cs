using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Payments;

public static class PaymentRules
{
    public static bool Collectible(InvoiceStatus status) => status is InvoiceStatus.ISSUED or InvoiceStatus.PARTIALLY_PAID;
    public static long Payable(Invoice invoice)
    {
        BillingActor.Require(Collectible(invoice.Status) && invoice.TotalAmount > invoice.PaidAmount, 409, "INVOICE_NOT_PAYABLE");
        var amount = invoice.TotalAmount - invoice.PaidAmount;
        BillingActor.Require(amount == decimal.Truncate(amount) && amount is >= 1000 and <= 50000000,
            422, "PAYMENT_AMOUNT_UNSUPPORTED");
        return (long)amount;
    }
    public static void Access(BillingIdentity? identity, Invoice invoice, bool initiation)
    {
        BillingActor.Require(identity is not null, 401, "UNAUTHENTICATED");
        var user = identity!;
        var payer = user.RoleKind == "SYSTEM" && (
            invoice.PayerType == PayerType.COMPANY && user.RoleCode == "BUSINESS_OWNER" && user.ScopeType == "COMPANY" && user.ScopeId == invoice.PayerId ||
            invoice.PayerType == PayerType.TENANT && user.RoleCode == "ASSOCIATION_ADMIN" && user.ScopeType == "TENANT" && user.ScopeId == invoice.PayerId);
        var reader = !initiation && user.RoleKind == "SYSTEM" && (
            user.RoleCode == "SUPER_ADMIN" && user.ScopeType == "PLATFORM" && user.ScopeId is null ||
            user.RoleCode == "ASSOCIATION_ADMIN" && user.ScopeType == "TENANT" && user.ScopeId == invoice.TenantId);
        BillingActor.Require(payer || reader, 403, "PAYMENT_SCOPE_FORBIDDEN");
    }
    public static PaymentIntentView View(PaymentIntent intent) => new(intent.PaymentIntentId, intent.InvoiceId, intent.ClientRequestId,
        intent.RequestedAmount, intent.Status, intent.ProviderReference, intent.CreatedAt, intent.UpdatedAt,
        intent.ProviderStatus, intent.ProviderAmountPaid);
}
