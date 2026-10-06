using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.DeleteVisibilityPolicy;

public sealed record DeleteVisibilityPolicyCommand(Guid CompanyId, VisibilityResourceType ResourceType, VersionCommand Input) : ICommand<bool>;
