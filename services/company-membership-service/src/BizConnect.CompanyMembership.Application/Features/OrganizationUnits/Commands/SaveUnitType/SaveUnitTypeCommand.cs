using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SaveUnitType;

public sealed record SaveUnitTypeCommand(Guid TenantId, Guid? UnitTypeId, UnitTypeInput Input) : ICommand<OrganizationUnitType>;
