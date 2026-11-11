using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RunEngagementNarrativeJob;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands;

// FN-058-02 Request AI analysis and view results
public sealed class RunEngagementNarrativeJobTests
{
    private readonly FakeNarrativeJobs _jobs = new();
    private readonly FakeNarrative _ai = new();

    private Task Run() => new RunEngagementNarrativeJobCommandHandler(_jobs, new FakePackagePolicy(), _ai).Handle(
        new RunEngagementNarrativeJobCommand(new EngagementNarrativeJob { JobId = Guid.NewGuid(), TenantId = TestData.Tenant, CompanyId = Guid.NewGuid(), Attempts = 1 }, Guid.NewGuid()), default);

    [Fact, UnitCase("FN-058-02", "UTCID07", "A", Pre = "AI client throws an unexpected error", Input = "run job",
        Return = "Job failed with AI_DEPENDENCY_UNAVAILABLE; provider detail hidden")]
    public async Task FN058_02_UTCID07_UnexpectedErrorFailsWithPublicCode()
    {
        _ai.Failure = new InvalidOperationException("provider said: secret");

        await Run();

        Assert.Equal("AI_DEPENDENCY_UNAVAILABLE", _jobs.Completed!.Value.Error);
    }
}
