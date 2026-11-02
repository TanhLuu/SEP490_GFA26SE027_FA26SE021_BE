using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
public static class PackageTermRules
{
    public static DateTimeOffset End(DateTimeOffset start, string cycle) => cycle switch
    {
        "MONTHLY" => BizConnect.Time.VietnamTime.AddMonths(start, 1),
        "YEARLY" => BizConnect.Time.VietnamTime.AddYears(start, 1),
        _ => throw new BusinessException(409, "INVALID_PACKAGE_CYCLE")};
}
