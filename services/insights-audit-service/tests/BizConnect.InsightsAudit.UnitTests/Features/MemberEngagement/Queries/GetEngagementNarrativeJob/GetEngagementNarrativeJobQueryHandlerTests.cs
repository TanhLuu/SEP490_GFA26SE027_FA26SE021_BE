using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;

public sealed class GetEngagementNarrativeJobQueryHandlerTests
{
    private readonly FakeNarrativeJobs _jobs = new();
    private readonly FakePackagePolicy _policy = new();

    private Task<EngagementNarrativeJobView> Get(Guid id, TestActor? actor = null) =>
        new GetEngagementNarrativeJobQueryHandler(actor ?? new TestActor(), _jobs, _policy).Handle(new GetEngagementNarrativeJobQuery(TestData.Tenant, id), default);

    [Fact]
    public Task UnknownJobIsNotFound() => Expect.Failure(() => Get(Guid.NewGuid()), 404, "AI_ANALYSIS_JOB_NOT_FOUND");

    [Fact]
    public Task FinancialAnalysisNeedsFinancialPermission()
    {
        var job = _jobs.Add(EngagementJobStatus.SUCCEEDED, financial: true);
        return Expect.Failure(() => Get(job.JobId), 403, "FORBIDDEN");
    }
}
