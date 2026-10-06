using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SetUnitTypeActive;

public sealed record SetUnitTypeActiveCommand(Guid TenantId, Guid UnitTypeId, bool Active) : ICommand<OrganizationUnitType>;
