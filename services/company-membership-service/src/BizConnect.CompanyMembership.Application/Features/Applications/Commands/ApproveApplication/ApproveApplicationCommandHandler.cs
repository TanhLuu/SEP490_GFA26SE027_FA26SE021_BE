using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;

public sealed class ApproveApplicationCommandHandler(MembershipApprovalService approvals) : IRequestHandler<ApproveApplicationCommand, MembershipApprovalResult>
{
    public Task<MembershipApprovalResult> Handle(ApproveApplicationCommand request, CancellationToken cancellationToken)
        => approvals.ApproveAsync(request.TenantId, request.ApplicationId, request.Input, cancellationToken);
}
