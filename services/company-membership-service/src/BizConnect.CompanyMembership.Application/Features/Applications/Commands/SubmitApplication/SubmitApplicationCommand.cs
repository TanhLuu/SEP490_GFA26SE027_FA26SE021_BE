using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;
public sealed record SubmitApplicationCommand(Guid ApplicationId, VersionCommand Input) : ICommand<MembershipApplicationView>;
