using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListTierBenefits;

public sealed record ListTierBenefitsQuery(Guid TenantId, Guid TierId) : IQuery<IReadOnlyList<MembershipTierBenefit>>;
