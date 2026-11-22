using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Insights.Queries.ReadEngagementPayments;
public sealed class ReadEngagementPaymentsQueryHandler(IEngagementPaymentStore store) : IRequestHandler<ReadEngagementPaymentsQuery, EngagementPaymentFacts>
{
    public Task<EngagementPaymentFacts> Handle(ReadEngagementPaymentsQuery request, CancellationToken ct) => store.ReadAsync(request.TenantId, request.CompanyId, ct);
}
