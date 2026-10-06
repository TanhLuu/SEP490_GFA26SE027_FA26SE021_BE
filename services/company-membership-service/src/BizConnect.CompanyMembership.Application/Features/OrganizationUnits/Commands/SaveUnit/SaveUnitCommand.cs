using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SaveUnit;

public sealed record SaveUnitCommand(Guid TenantId, Guid? UnitId, OrganizationUnitInput Input) : ICommand<OrganizationUnit>;
