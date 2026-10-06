using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveVisibilityPolicy;

public sealed record SaveVisibilityPolicyCommand(Guid CompanyId, VisibilityResourceType ResourceType, VisibilityInput Input) : ICommand<CompanyVisibilityPolicy>;
