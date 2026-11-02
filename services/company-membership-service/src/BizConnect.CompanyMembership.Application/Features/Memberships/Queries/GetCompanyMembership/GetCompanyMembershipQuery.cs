using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;
public sealed record GetCompanyMembershipQuery(Guid CompanyId, Guid MembershipId) : IQuery<Membership>;
