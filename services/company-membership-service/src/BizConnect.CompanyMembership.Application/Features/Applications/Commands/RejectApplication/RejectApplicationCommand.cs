using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;
public sealed record RejectApplicationCommand(Guid TenantId, Guid ApplicationId, ApplicationRejectionInput Input) : ICommand<MembershipApplicationView>, ITenantMutation;
