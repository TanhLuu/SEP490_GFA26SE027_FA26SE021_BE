using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
namespace BizConnect.BillingPayment.Application.Finance;
public static class FinancialRules
{
    public static void Admin(BillingIdentity? user, Invoice invoice)
    {
        BillingActor.Require(user is not null, 401, "UNAUTHENTICATED");
        var allowed = user!.RoleKind == "SYSTEM" && (invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION
            ? user.RoleCode == "SUPER_ADMIN" && user.ScopeType == "PLATFORM" && user.ScopeId is null
            : user.RoleCode == "ASSOCIATION_ADMIN" && user.ScopeType == "TENANT" && user.ScopeId == invoice.TenantId);
        BillingActor.Require(allowed, 403, "FINANCIAL_ADMINISTRATION_FORBIDDEN");
    }
    public static void Reconcile(BillingIdentity? user) => BillingActor.Require(user?.RoleKind == "SYSTEM" &&
        user.RoleCode == "SUPER_ADMIN" && user.ScopeType == "PLATFORM" && user.ScopeId is null, user is null ? 401 : 403, "RECONCILIATION_FORBIDDEN");
    public static void Payment(Invoice invoice, PaymentTransaction payment)
    {
        BillingActor.Require(payment.TransactionType == TransactionType.PAYMENT && payment.Status == PaymentTransactionStatus.SUCCEEDED &&
            payment.PaymentIntentId is not null && payment.VerifiedAt is not null && payment.Amount > 0 &&
            payment.Currency == invoice.Currency, 422, "PAYMENT_NOT_REFUNDABLE");
    }
    public static void Request(RefundRequest request)
    {
        BillingActor.Require(request.RefundId != Guid.Empty && request.Amount >= 1000 && request.Amount <= 50000000 &&
            request.Amount == decimal.Truncate(request.Amount) && !string.IsNullOrWhiteSpace(request.Reason) &&
            request.Reason.Length <= 500 && !request.Reason.Any(char.IsControl), 400, "INVALID_REFUND_REQUEST");
    }
    public static RefundView View(Refund r) => new(r.RefundId,r.InvoiceId,r.OriginalTransactionId,r.Amount,r.Reason,r.Status,r.ProviderRefundId,r.RequestedAt,r.CompletedAt);
    public static ReceiptView View(Receipt r) => new(r.ReceiptId,r.InvoiceId,r.PaymentTransactionId,r.ReceiptNumber,r.IssuedAt,r.ObjectKey);
    public static bool RefundFailure(int code) => code is 1080 or 1081 or 1088 || Payments.PaymentRules.FinalFailure(code);
    public static MatchStatus Match(bool providerSuccess, long providerId, decimal providerAmount, PaymentTransaction? local)
    {
        if (!providerSuccess) return local is null ? MatchStatus.MATCHED : MatchStatus.MISSING_PROVIDER;
        if (local is null) return MatchStatus.MISSING_SYSTEM;
        if (local.ProviderTransactionId != providerId.ToString(System.Globalization.CultureInfo.InvariantCulture))
            return MatchStatus.MISSING_PROVIDER;
        return local.Amount == providerAmount ? MatchStatus.MATCHED : MatchStatus.AMOUNT_MISMATCH;
    }
}
