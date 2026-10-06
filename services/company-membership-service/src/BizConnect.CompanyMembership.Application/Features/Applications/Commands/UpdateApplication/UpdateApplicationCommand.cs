using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.UpdateApplication;

public sealed record UpdateApplicationCommand(Guid ApplicationId, ApplicationUpdateInput Input) : ICommand<MembershipApplicationView>;
