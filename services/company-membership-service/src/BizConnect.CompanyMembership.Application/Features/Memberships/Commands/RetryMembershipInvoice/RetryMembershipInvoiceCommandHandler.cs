using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.RetryMembershipInvoice;

public sealed class RetryMembershipInvoiceCommandHandler(MembershipApprovalService approvals) : IRequestHandler<RetryMembershipInvoiceCommand, MembershipInvoiceResult>
{
    public Task<MembershipInvoiceResult> Handle(RetryMembershipInvoiceCommand request, CancellationToken cancellationToken)
        => approvals.RetryAsync(request.TenantId, request.MembershipId, request.Input, cancellationToken);
}
