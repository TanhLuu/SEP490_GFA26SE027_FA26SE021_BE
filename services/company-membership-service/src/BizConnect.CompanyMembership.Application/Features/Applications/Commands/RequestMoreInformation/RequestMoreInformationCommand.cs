using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RequestMoreInformation;

public sealed record RequestMoreInformationCommand(Guid TenantId, Guid ApplicationId, MoreInformationInput Input) : ICommand<MembershipInformationRequest>;
