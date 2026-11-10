using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Common;

/// <summary>The Super Admin reads only invoices an association pays to the platform. Business invoices to an
/// association stay with that association; the Super Admin sees them only as revenue totals.</summary>
public static class PlatformInvoiceScope
{
    public static bool IsSuperAdmin(BillingIdentity? identity) =>
        identity is { RoleKind: "SYSTEM", RoleCode: "SUPER_ADMIN", ScopeType: "PLATFORM" };

    public static bool Visible(Invoice invoice) => invoice.PayeeType == PayeeType.PLATFORM;
}
