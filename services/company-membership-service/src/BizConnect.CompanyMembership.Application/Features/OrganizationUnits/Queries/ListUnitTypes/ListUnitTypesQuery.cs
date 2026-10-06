using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.ListUnitTypes;

public sealed record ListUnitTypesQuery(Guid TenantId, int PageNumber, int PageSize) : IQuery<MembershipPage<OrganizationUnitType>>;
