using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;
public sealed record ApproveApplicationCommand(Guid TenantId, Guid ApplicationId, VersionCommand Input) : ICommand<MembershipApprovalResult>, ITenantMutation;
