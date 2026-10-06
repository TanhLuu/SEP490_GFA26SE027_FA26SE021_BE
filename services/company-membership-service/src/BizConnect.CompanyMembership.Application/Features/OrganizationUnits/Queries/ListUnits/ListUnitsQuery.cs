using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.ListUnits;

public sealed record ListUnitsQuery(Guid TenantId, int PageNumber, int PageSize) : IQuery<MembershipPage<OrganizationUnit>>;
