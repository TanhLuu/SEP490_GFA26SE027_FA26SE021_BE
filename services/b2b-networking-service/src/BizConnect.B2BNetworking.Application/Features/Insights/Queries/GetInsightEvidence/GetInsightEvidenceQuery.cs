using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightEvidence;

/// <summary>Service-to-service read for Insights; no signed-in actor.</summary>
public sealed record GetInsightEvidenceQuery(Guid? Tenant, string Channel, Guid? After, int Size) : IQuery<InsightEvidencePage>, ISystemRequest;
