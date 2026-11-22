using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.QueueEngagementNarrative;

public sealed class QueueEngagementNarrativeCommandHandlerTests
{
    private readonly FakeNarrativeJobs _jobs = new();
    private readonly EngagementNarrativeWakeup _wakeup = new();

    private Task<EngagementNarrativeJobView> Queue(Guid company) =>
        new QueueEngagementNarrativeCommandHandler(new TestActor(), _jobs, new FakePackagePolicy(), _wakeup)
            .Handle(new QueueEngagementNarrativeCommand(TestData.Tenant, company, Guid.NewGuid()), default);

    private async Task<MemberAssessmentFacts> QueueWithFlag(Func<Guid, Domain.Entities.MemberEngagementFlag> flagFor)
    {
        var facts = new FakeFacts();
        var company = facts.Add([0, 0, 0, 0], [3, 2, 1, 0], TestData.T0.AddDays(10));
        var store = new FakeFlagStore();
        store.Flags.Add(flagFor(company));
        await new QueueEngagementNarrativeCommandHandler(new TestActor(), _jobs, new FakePackagePolicy(), _wakeup, facts, store)
            .Handle(new QueueEngagementNarrativeCommand(TestData.Tenant, company, Guid.NewGuid()), default);
        return MemberAssessmentContract.Facts(_jobs.Prepared!);
    }

    private static Domain.Entities.MemberEngagementFlag Flag(Guid company, Guid? membership = null) => new()
    {
        FlagId = Guid.NewGuid(), TenantId = TestData.Tenant, CompanyId = company, MembershipId = membership ?? Guid.Empty,
        Classification = EngagementClassification.NEEDS_ATTENTION, Probability = 0.8m, EvaluatedAt = TestData.T0, PeriodDate = new(2026, 11, 1),
        ReasonsJson = EngagementFlagJson.Write(new[] { new FlagReason("months_to_term_end", "RAISES", "Kỳ hội viên kết thúc sau 10 ngày.") })
    };

    private async Task<MemberAssessmentFacts> QueueWithFlagForSameMembership()
    {
        var facts = new SameMembershipFacts();
        var store = new FakeFlagStore();
        store.Flags.Add(Flag(facts.Company, facts.Membership));
        await new QueueEngagementNarrativeCommandHandler(new TestActor(), _jobs, new FakePackagePolicy(), _wakeup, facts, store)
            .Handle(new QueueEngagementNarrativeCommand(TestData.Tenant, facts.Company, Guid.NewGuid()), default);
        return MemberAssessmentContract.Facts(_jobs.Prepared!);
    }

    private sealed class SameMembershipFacts : IEngagementAssessmentFacts
    {
        public Guid Company { get; } = Guid.NewGuid();
        public Guid Membership { get; } = Guid.NewGuid();
        public Task<MemberAssessmentFacts> ReadAsync(Guid tenant, Guid company, bool financialRead, Guid correlation, CancellationToken ct, DateTimeOffset? windowEnd = null) =>
            Task.FromResult(new MemberAssessmentFacts(tenant, company, Membership, "Công ty A", [], TestData.T0.AddDays(-30), TestData.T0, TestData.T0.AddDays(10), false,
                null, false, null, null, MemberAssessmentContract.Codes.Select(c => new MemberActivity(c, 0, null, true)).ToArray()));
    }

    [Fact]
    public async Task QueuesAnalysisAndWakesWorker()
    {
        var next = _wakeup.Next;

        var job = await Queue(Guid.NewGuid());

        Assert.Equal(EngagementJobStatus.QUEUED, job.Status);
        Assert.True(next.IsCompleted);
    }

    [Fact]
    public async Task EmptyCompanyIsRejected()
    {
        await Expect.Failure(() => Queue(Guid.Empty), 400, "INVALID_SUBJECT");
        Assert.Empty(_jobs.Views);
    }

    [Fact]
    public async Task AnalysisReceivesTheClassification()
    {
        var same = await QueueWithFlagForSameMembership();
        Assert.Equal(("NEEDS_ATTENTION", "Kỳ hội viên kết thúc sau 10 ngày."), (same.ModelClassification!.Result, Assert.Single(same.ModelClassification.Reasons)));
    }

    [Fact]
    public async Task ClassificationOfAnotherMembershipIsIgnored() =>
        Assert.Null((await QueueWithFlag(company => Flag(company, Guid.NewGuid()))).ModelClassification);
}
