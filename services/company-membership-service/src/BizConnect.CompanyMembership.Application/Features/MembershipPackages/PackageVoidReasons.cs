using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
/// <summary>Reasons recorded by the system itself when a pending purchase ends without the business asking.</summary>
public static class PackageVoidReasons
{
    public const string BuyerCancelled = "Doanh nghiệp hủy khoản mua chưa thanh toán";
    public const string AssociationCancelled = "Hiệp hội hủy khoản mua chưa thanh toán";
    public const string Overdue = "Quá hạn thanh toán";
    public const string BillingVoid = "Hóa đơn bị hủy tại hệ thống thanh toán";
    public const string PurchaseVoidAction = "PACKAGE_PURCHASE_VOID";
}
