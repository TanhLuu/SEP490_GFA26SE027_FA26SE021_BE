using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.WithdrawApplication;
/// <summary>The Business Owner takes back a join request the association has not decided yet.</summary>
public sealed record WithdrawApplicationCommand(Guid ApplicationId, VersionCommand Input) : ICommand<MembershipApplicationView>;
