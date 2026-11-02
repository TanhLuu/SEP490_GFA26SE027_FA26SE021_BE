using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
public sealed record GetMembershipHistoryQuery(Guid TenantId, Guid MembershipId) : IQuery<IReadOnlyList<MembershipHistory>>;
