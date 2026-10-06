using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetRequirement;

public sealed record GetRequirementQuery(Guid TenantId, Guid RequirementId) : IQuery<MembershipRequirement>;
