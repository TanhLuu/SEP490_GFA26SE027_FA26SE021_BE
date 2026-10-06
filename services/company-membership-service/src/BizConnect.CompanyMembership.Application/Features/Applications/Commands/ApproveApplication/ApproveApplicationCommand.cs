using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;

public sealed record ApproveApplicationCommand(Guid TenantId, Guid ApplicationId, MembershipApprovalInput Input) : ICommand<MembershipApprovalResult>;
