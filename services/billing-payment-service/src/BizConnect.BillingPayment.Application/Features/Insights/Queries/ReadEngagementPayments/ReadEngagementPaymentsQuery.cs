using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Insights.Queries.ReadEngagementPayments;
public sealed record ReadEngagementPaymentsQuery(Guid TenantId, Guid CompanyId) : IRequest<EngagementPaymentFacts>;
