using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RespondRequirement;

public sealed record RespondRequirementCommand(Guid ApplicationId, Guid ApplicationRequirementId, InformationResponseInput Input) : ICommand<MembershipApplicationRequirement>;
