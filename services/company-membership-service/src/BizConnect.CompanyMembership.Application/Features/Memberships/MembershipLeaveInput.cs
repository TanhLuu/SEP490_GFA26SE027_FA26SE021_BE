using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public sealed class MembershipLeaveInput : VersionCommand
{
    public bool CancelPendingPurchase { get; init; }
}
