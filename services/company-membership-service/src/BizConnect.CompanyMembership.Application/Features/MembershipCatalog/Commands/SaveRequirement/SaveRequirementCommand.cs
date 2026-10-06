using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SaveRequirement;

public sealed record SaveRequirementCommand(Guid TenantId, Guid? RequirementId, RequirementInput Input) : ICommand<MembershipRequirement>;
