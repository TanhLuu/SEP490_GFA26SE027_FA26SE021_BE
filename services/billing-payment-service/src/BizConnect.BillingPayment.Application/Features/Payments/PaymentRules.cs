using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.Payments;
public static class PaymentRules
{
    public static bool Collectible(InvoiceStatus status) => status == InvoiceStatus.ISSUED;
    public static long Payable(Invoice invoice)
    {
        BillingActor.Require(Collectible(invoice.Status) && invoice.PaidAmount == 0 && invoice.TotalAmount > 0, 409, "INVOICE_NOT_PAYABLE");
        var amount = invoice.TotalAmount;
        BillingActor.Require(Domain.Policies.ConfigurationRules.PayableAmount(amount), 422, "PAYMENT_AMOUNT_UNSUPPORTED");
        return (long)amount;
    }

    /// <summary>Only an in-app page may be the return target: relative, inside a role area, no scheme or host tricks.</summary>
    public static void ReturnPath(string? path) => BillingActor.Require(path is null || path.Length <= 300 && (path.StartsWith("/business/", StringComparison.Ordinal) || path.StartsWith("/association/", StringComparison.Ordinal)) && !path.Contains("//", StringComparison.Ordinal) && !path.Contains('\\') && !path.Any(char.IsControl), 400, "INVALID_RETURN_PATH");
    public static void Access(BillingIdentity? identity, Invoice invoice, bool initiation)
    {
        BillingActor.Require(identity is not null, 401, "UNAUTHENTICATED");
        var user = identity!;
        var payer = user.RoleKind == "SYSTEM" && (invoice.PayerType == PayerType.COMPANY && user.RoleCode == "BUSINESS_OWNER" && user.ScopeType == "COMPANY" && user.ScopeId == invoice.PayerId || invoice.PayerType == PayerType.TENANT && user.RoleCode == "ASSOCIATION_ADMIN" && user.ScopeType == "TENANT" && user.ScopeId == invoice.PayerId);
        var reader = !initiation && user.RoleKind == "SYSTEM" && (user.RoleCode == "SUPER_ADMIN" && user.ScopeType == "PLATFORM" && user.ScopeId is null && PlatformInvoiceScope.Visible(invoice) || user.RoleCode == "ASSOCIATION_ADMIN" && user.ScopeType == "TENANT" && user.ScopeId == invoice.TenantId);
        // Association staff allowed to read fee invoices also see their payments and receipts (never start one).
        var staff = !initiation && user.RoleKind == "CUSTOM" && user.ScopeType == "TENANT" && user.ScopeId == invoice.TenantId &&
            invoice.PayerType == PayerType.COMPANY && user.Has(BillingPermissions.InvoiceRead);
        BillingActor.Require(payer || reader || staff, 403, "PAYMENT_SCOPE_FORBIDDEN");
    }

    public static void Receiver(BillingIdentity? identity, Invoice invoice)
    {
        BillingActor.Require(identity is not null, 401, "UNAUTHENTICATED");
        var user = identity!;
        var receiver = user.RoleKind == "SYSTEM" && (invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId is null && user.RoleCode == "SUPER_ADMIN" && user.ScopeType == "PLATFORM" && user.ScopeId is null || invoice.SourceType is InvoiceSourceType.MEMBERSHIP_FEE or InvoiceSourceType.EVENT_FEE && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == invoice.TenantId && user.RoleCode == "ASSOCIATION_ADMIN" && user.ScopeType == "TENANT" && user.ScopeId == invoice.PayeeId);
        BillingActor.Require(receiver, 403, "INVOICE_RECEIVER_REQUIRED");
    }

    public static PaymentIntentView View(PaymentIntent intent) => new(intent.PaymentIntentId, intent.InvoiceId, intent.ClientRequestId, intent.RequestedAmount, intent.Status, intent.ProviderReference, intent.CreatedAt, intent.UpdatedAt, intent.ProviderStatus, intent.ProviderAmountPaid, intent.ExpiresAt, intent.ProviderSyncedAt, PayOsPaymentDetails.Read(intent.ProviderDetails));
}
