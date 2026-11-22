using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Insights.Queries.ReadInsightEvidence;
public sealed record ReadInsightEvidenceQuery(Guid? Tenant, string Channel, Guid? After, int Size) : IRequest<InsightEvidencePage>;
