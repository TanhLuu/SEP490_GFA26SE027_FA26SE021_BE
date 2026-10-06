using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.GetUnitType;

public sealed record GetUnitTypeQuery(Guid TenantId, Guid UnitTypeId) : IQuery<OrganizationUnitType>;
