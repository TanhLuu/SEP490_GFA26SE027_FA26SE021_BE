using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.ListTiers;

public sealed record ListTiersQuery(Guid TenantId, ActiveStatus? Status, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipTier>>;
