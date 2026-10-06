using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.OrganizationUnits.Commands.SetUnitParticipation;

public sealed record SetUnitParticipationCommand(Guid TenantId, Guid UnitId, Guid MembershipId, bool Join, VersionCommand Input) : ICommand<OrganizationUnitMembership>;
