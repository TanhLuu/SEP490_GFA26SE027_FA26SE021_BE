using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public sealed class MembershipLeaveInput : VersionCommand
{
    public bool CancelPendingPurchase { get; init; }
}
