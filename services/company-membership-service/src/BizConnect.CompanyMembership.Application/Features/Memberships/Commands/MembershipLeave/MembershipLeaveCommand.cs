using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipLeave;
public sealed record MembershipLeaveCommand(Guid company, Guid id, VersionCommand input) : IRequest<Membership>;
