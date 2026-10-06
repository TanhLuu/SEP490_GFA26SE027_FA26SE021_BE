using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListApplicationRequirements;

public sealed record ListApplicationRequirementsQuery(Guid ApplicationId) : IQuery<IReadOnlyList<MembershipApplicationRequirement>>;
