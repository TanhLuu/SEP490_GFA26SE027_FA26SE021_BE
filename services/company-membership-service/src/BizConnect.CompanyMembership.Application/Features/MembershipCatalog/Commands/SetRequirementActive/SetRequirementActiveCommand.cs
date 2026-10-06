using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetRequirementActive;

public sealed record SetRequirementActiveCommand(Guid TenantId, Guid RequirementId, VersionCommand Input, bool Active) : ICommand<MembershipRequirement>;
