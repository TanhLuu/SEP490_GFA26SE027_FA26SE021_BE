using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementNarrativeJob;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries;

// FN-058-02 Request AI analysis and view results
public sealed class GetEngagementNarrativeJobTests
{
    private readonly FakeNarrativeJobs _jobs = new();
    private readonly FakePackagePolicy _policy = new();

    private Task<EngagementNarrativeJobView> Get(Guid id, TestActor? actor = null) =>
        new GetEngagementNarrativeJobQueryHandler(actor ?? new TestActor(), _jobs, _policy).Handle(new GetEngagementNarrativeJobQuery(TestData.Tenant, id), default);

    [Fact, UnitCase("FN-058-02", "UTCID05", "A", Pre = "None", Input = "unknown job id", Return = "Not found", Exception = "InsightsFailure 404 AI_ANALYSIS_JOB_NOT_FOUND")]
    public Task FN058_02_UTCID05_UnknownJobIsNotFound() => Expect.Failure(() => Get(Guid.NewGuid()), 404, "AI_ANALYSIS_JOB_NOT_FOUND");

    [Fact, UnitCase("FN-058-02", "UTCID06", "A", Pre = "Analysis used invoice data; viewer lacks financial permission", Input = "job id",
        Return = "Refused", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_02_UTCID06_FinancialAnalysisNeedsFinancialPermission()
    {
        var job = _jobs.Add(EngagementJobStatus.SUCCEEDED, financial: true);
        return Expect.Failure(() => Get(job.JobId), 403, "FORBIDDEN");
    }
}
