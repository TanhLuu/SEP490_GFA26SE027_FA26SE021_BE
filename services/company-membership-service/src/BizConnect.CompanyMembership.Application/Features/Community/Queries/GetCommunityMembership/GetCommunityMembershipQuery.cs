using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityMembership;
public sealed record GetCommunityMembershipQuery(Guid TenantId, Guid CompanyId) : IQuery<MembershipContext>;
