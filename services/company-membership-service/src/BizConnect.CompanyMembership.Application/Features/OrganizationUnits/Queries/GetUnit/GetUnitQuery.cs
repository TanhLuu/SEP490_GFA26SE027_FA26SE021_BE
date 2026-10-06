using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Queries.GetUnit;

public sealed record GetUnitQuery(Guid TenantId, Guid UnitId) : IQuery<OrganizationUnit>;
