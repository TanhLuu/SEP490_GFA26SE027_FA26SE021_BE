using MediatR;

using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership;
public sealed record LeaveCompanyMembershipCommand(Guid company, Guid id, MembershipLeaveInput input) : IRequest<MembershipView>;
