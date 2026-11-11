using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.Insights;
using BizConnect.PlatformTenant.Application.Features.Insights.Queries.ReadInsightEvidence;

namespace BizConnect.PlatformTenant.UnitTests.Features.Insights.Queries;

// FN-013-01 Look up associations and operational status
public sealed class ReadInsightEvidenceTests
{
    private readonly FakeTenantStore _store = new();

    private Task<InsightEvidencePage> Read(ReadInsightEvidenceQuery request, CancellationToken ct = default) =>
        new ReadInsightEvidenceQueryHandler(_store).Handle(request, ct);

}
