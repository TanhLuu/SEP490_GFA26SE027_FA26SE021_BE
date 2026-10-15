using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeePolicy.Queries.Resolve;

public sealed record ResolveQuery(
    Guid TenantId,
    Guid MembershipPackageId) : IQuery<MembershipFeePolicyResult>;
