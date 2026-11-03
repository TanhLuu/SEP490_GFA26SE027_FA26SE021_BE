using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public static class MembershipManagementRules
{
    public static void Reason(string? reason) => Rules.Require(!string.IsNullOrWhiteSpace(reason) && reason.Length <= 2000, 400, "REASON_REQUIRED");
}
