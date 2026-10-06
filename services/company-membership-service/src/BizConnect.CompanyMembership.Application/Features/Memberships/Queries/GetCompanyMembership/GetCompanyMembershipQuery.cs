using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;

public sealed record GetCompanyMembershipQuery(Guid CompanyId, Guid MembershipId) : IQuery<Membership>;
