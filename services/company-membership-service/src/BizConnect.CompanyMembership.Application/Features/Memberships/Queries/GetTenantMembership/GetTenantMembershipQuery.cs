using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
public sealed record GetTenantMembershipQuery(Guid TenantId, Guid MembershipId) : IQuery<Membership>;
