using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeePolicy.Queries.Resolve;

public sealed class ResolveQueryHandler(MembershipFeePolicyService service)
    : IRequestHandler<ResolveQuery, MembershipFeePolicyResult>
{
    public Task<MembershipFeePolicyResult> Handle(ResolveQuery request, CancellationToken cancellationToken) =>
        service.ResolveAsync(request.TenantId, request.MembershipPackageId, cancellationToken);
}
