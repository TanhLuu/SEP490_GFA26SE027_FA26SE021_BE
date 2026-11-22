using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightEvidence;

public sealed class GetInsightEvidenceQueryHandler(IInsightsReader reader) : IRequestHandler<GetInsightEvidenceQuery, InsightEvidencePage>
{
    public Task<InsightEvidencePage> Handle(GetInsightEvidenceQuery r, CancellationToken ct) => reader.EvidenceAsync(r.Tenant, r.Channel, r.After, r.Size, ct);
}
