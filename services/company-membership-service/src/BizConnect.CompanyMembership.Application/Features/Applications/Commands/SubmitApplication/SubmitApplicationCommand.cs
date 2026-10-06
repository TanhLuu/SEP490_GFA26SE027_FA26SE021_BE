using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;

public sealed record SubmitApplicationCommand(Guid ApplicationId, VersionCommand Input, bool Resubmit) : ICommand<MembershipApplicationView>;
