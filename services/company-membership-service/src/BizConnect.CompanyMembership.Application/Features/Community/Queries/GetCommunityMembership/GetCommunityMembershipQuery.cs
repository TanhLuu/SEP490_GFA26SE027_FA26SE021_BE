using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Community;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetCommunityMembership;
public sealed record GetCommunityMembershipQuery(Guid TenantId, Guid CompanyId) : IQuery<MembershipContext>;
