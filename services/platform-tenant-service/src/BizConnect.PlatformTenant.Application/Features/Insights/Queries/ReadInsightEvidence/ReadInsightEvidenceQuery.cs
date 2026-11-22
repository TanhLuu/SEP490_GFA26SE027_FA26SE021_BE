using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.Insights.Queries.ReadInsightEvidence;
public sealed record ReadInsightEvidenceQuery(Guid? Tenant, string Channel, Guid? After, int Size) : IRequest<InsightEvidencePage>;
