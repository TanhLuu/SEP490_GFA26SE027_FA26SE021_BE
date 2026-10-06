using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;

public sealed record CreateApplicationCommand(Guid CompanyId, ApplicationCreateInput Input) : ICommand<MembershipApplicationView>;
