using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public static class MembershipManagementRules
{
    public static bool Transition(MembershipStatus from, MembershipStatus to) => to == MembershipStatus.SUSPENDED && from == MembershipStatus.ACTIVE || to == MembershipStatus.CANCELLED && from != MembershipStatus.CANCELLED;
    public static void Reason(string? reason) => Rules.Require(!string.IsNullOrWhiteSpace(reason) && reason.Length <= 2000, 400, "REASON_REQUIRED");
}
