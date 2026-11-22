using BizConnect.CommunityEvent.Application.Features.Insights;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightEvidence;
public sealed record ReadInsightEvidenceQuery(Guid? Tenant, string Channel, Guid? After, int Size) : IRequest<InsightEvidencePage>;
