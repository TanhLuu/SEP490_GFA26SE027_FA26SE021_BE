using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Insights.Queries.GetInsightEvidence;

public sealed record GetInsightEvidenceQuery(Guid? Tenant, string Channel, Guid? After, int Size) : IQuery<InsightEvidencePage>;
