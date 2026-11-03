using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;
public sealed record CreateApplicationCommand(Guid CompanyId, ApplicationCreateInput Input) : ICommand<MembershipApplicationView>;
