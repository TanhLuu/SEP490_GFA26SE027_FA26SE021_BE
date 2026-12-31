using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.QueueEngagementNarrative;

/// <summary>
/// "AI phân tích" first brings the member's classification up to date when it is stale, then queues the analysis from the
/// same facts. Payment facts are included only for finance readers, and only the classification of the same membership
/// is given to the AI. A newly queued job wakes the worker.
/// </summary>
[Trait("Scope", "Core")]
public sealed class QueueEngagementNarrativeCommandHandlerTests
{
    private readonly MemberRefreshWorld _world = new();
    private readonly FakeNarrativeJobs _jobs = new();
    private readonly EngagementNarrativeWakeup _wakeup = new();

    private Task<EngagementNarrativeJobView> Queue(Guid company, TestActor? actor = null, bool refresh = true, Guid? requestId = null) =>
        new QueueEngagementNarrativeCommandHandler(actor ?? new TestActor(), _jobs, _world.Policy,
                new MemberCareReader(new FakeOpenActivities(new OpenActivity("EVENT", "Gặp mặt đầu xuân", TestData.T0.AddDays(5))), new FixedClock(TestData.T0)), _wakeup, _world.Facts, _world.Store,
                refresh ? _world.Refresher() : null)
            .Handle(new QueueEngagementNarrativeCommand(TestData.Tenant, company, requestId ?? Guid.NewGuid()), default);

    private MemberAssessmentFacts PreparedFacts() => MemberAssessmentContract.Facts(_jobs.Prepared!);

    [Trait("Type", "N")]
    [Fact]
    public async Task StaleMemberIsRefreshedAndTheAnalysisUsesTheNewClassification()
    {
        var actor = new TestActor();
        var request = Guid.NewGuid();
        var next = _wakeup.Next;

        var job = await Queue(_world.Quiet, actor, requestId: request);

        Assert.Equal(EngagementJobStatus.QUEUED, job.Status);
        Assert.True(next.IsCompleted);
        Assert.Equal((_world.Quiet, actor.AccountId!.Value, request), (_jobs.Queued[0].Company, _jobs.Queued[0].Actor, _jobs.Queued[0].RequestId));
        Assert.Equal((EngagementClassification.NEEDS_ATTENTION, TestData.T0), (_world.Latest(_world.Quiet).Classification, _world.Latest(_world.Quiet).EvaluatedAt));
        Assert.Equal("NEEDS_ATTENTION", PreparedFacts().ModelClassification!.Result);
        // The AI text is written from the facts the refresh just read: three windows, no fourth read.
        Assert.Equal(3, _world.Facts.Reads);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task TheAnalysisIsGivenThisMembersOwnPointsAndARealActivity()
    {
        await Queue(_world.Quiet);

        var care = PreparedFacts().Care!;
        Assert.NotEmpty(care.Insights);
        Assert.InRange(care.Focus.Count, 1, MemberCareRules.MaxFocus);
        Assert.Contains(care.Focus, f => f.Occasion is null || f.Action.Contains(f.Occasion));
    }

    [Trait("Type", "N")]
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PaymentFactsReachTheAnalysisOnlyForFinanceReaders(bool finance)
    {
        var actor = finance ? new TestActor().With("INSIGHTS_FINANCIAL_READ") : new TestActor();

        await Queue(_world.Quiet, actor);

        Assert.Equal(finance, PreparedFacts().FinancialRead);
        Assert.Equal(finance, _world.Facts.FinancialReads[0]);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RepeatedRequestForAJobAlreadyRunningDoesNotWakeTheWorker()
    {
        _jobs.QueueStatus = EngagementJobStatus.RUNNING;
        var next = _wakeup.Next;

        await Queue(_world.Quiet);

        Assert.False(next.IsCompleted);
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData("company")]
    [InlineData("request")]
    public async Task MissingSubjectIsRejected(string missing)
    {
        await Expect.Failure(() => Queue(missing == "company" ? Guid.Empty : _world.Quiet, requestId: missing == "request" ? Guid.Empty : null),
            400, "INVALID_SUBJECT");

        Assert.Empty(_jobs.Queued);
        Assert.Equal(0, _world.Facts.Reads);
    }
}
