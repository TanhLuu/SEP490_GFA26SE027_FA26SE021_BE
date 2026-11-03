using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands;

// FN-058-02 Request AI analysis and view result
public sealed class QueueEngagementNarrativeTests
{
    private readonly FakeNarrativeJobs _jobs = new();
    private readonly EngagementNarrativeWakeup _wakeup = new();

    private Task<EngagementNarrativeJobView> Queue(Guid company) =>
        new QueueEngagementNarrativeCommandHandler(new TestActor(), _jobs, new FakePackagePolicy(), _wakeup)
            .Handle(new QueueEngagementNarrativeCommand(TestData.Tenant, company, Guid.NewGuid()), default);

    [Fact, UnitCase("FN-058-02", "UTCID01", "N", Pre = "Association admin", Input = "member company id", Return = "Job QUEUED and the analysis worker woken up")]
    public async Task FN058_02_UTCID01_QueuesAnalysisAndWakesWorker()
    {
        var next = _wakeup.Next;

        var job = await Queue(Guid.NewGuid());

        Assert.Equal(EngagementJobStatus.QUEUED, job.Status);
        Assert.True(next.IsCompleted);
    }

    [Fact, UnitCase("FN-058-02", "UTCID02", "A", Pre = "Association admin", Input = "empty company id", Return = "Nothing queued",
        Exception = "InsightsFailure 400 INVALID_SUBJECT")]
    public async Task FN058_02_UTCID02_EmptyCompanyIsRejected()
    {
        await Expect.Failure(() => Queue(Guid.Empty), 400, "INVALID_SUBJECT");
        Assert.Empty(_jobs.Views);
    }
}
