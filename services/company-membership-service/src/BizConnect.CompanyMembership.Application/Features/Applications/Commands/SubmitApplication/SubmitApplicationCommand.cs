using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;
public sealed record SubmitApplicationCommand(Guid ApplicationId, VersionCommand Input) : ICommand<MembershipApplicationView>;
