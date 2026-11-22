using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
public sealed record GetTenantMembershipQuery(Guid TenantId, Guid MembershipId) : IQuery<MembershipSummary>;
