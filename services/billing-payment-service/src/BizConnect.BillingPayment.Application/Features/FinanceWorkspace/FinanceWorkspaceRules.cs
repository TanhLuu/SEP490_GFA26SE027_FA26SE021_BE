using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
public static class FinanceWorkspaceRules
{
    public static void Page(int page, int size) => BillingActor.Require(page is >= 1 and <= 100000 && size is >= 1 and <= 100, 400, "INVALID_PAGINATION");
    // This is action availability, not permission to bypass PayOS closure or invoice version checks.
    public static bool CanCancel(Invoice invoice) => invoice.SourceType == InvoiceSourceType.PLATFORM_SUBSCRIPTION && invoice.PayeeType == PayeeType.PLATFORM && invoice.PayeeId is null && invoice.PaidAmount == 0 && invoice.Status is InvoiceStatus.DRAFT or InvoiceStatus.ISSUED;
}
