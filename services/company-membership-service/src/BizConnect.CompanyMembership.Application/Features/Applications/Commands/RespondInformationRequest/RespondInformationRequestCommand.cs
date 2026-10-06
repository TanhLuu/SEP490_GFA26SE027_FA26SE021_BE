using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RespondInformationRequest;

public sealed record RespondInformationRequestCommand(Guid ApplicationId, Guid RequestId, InformationRequestResponseInput Input) : ICommand<MembershipInformationRequest>;
