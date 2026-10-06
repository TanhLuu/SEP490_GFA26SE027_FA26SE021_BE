using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetTier;

public sealed record GetTierQuery(Guid TenantId, Guid TierId) : IQuery<MembershipTier>;
