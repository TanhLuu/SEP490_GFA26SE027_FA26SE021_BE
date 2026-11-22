using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
public sealed record GetMembershipHistoryQuery(Guid TenantId, Guid MembershipId) : IQuery<IReadOnlyList<MembershipHistoryView>>;
