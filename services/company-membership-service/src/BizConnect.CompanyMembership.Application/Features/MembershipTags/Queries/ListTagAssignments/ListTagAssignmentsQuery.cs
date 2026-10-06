using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipTags.Queries.ListTagAssignments;

public sealed record ListTagAssignmentsQuery(Guid TenantId, Guid MembershipId) : IQuery<IReadOnlyList<MembershipTag>>;
