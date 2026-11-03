using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership;
public sealed record LeaveCompanyMembershipCommand(Guid company, Guid id, MembershipLeaveInput input) : IRequest<Membership>;
