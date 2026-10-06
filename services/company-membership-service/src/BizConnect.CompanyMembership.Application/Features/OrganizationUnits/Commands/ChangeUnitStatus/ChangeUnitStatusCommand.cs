using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.ChangeUnitStatus;

public sealed record ChangeUnitStatusCommand(Guid TenantId, Guid UnitId, OrganizationUnitStatus Target) : ICommand<OrganizationUnit>;
