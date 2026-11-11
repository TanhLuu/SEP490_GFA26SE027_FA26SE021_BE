using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.QueueEngagementNarrative;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands;

// FN-058-02 Request AI analysis and view results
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

    [Fact, UnitCase("FN-058-02", "UTCID04", "A", Pre = "Association admin", Input = "empty company id", Return = "Nothing queued",
        Exception = "InsightsFailure 400 INVALID_SUBJECT")]
    public async Task FN058_02_UTCID04_EmptyCompanyIsRejected()
    {
        await Expect.Failure(() => Queue(Guid.Empty), 400, "INVALID_SUBJECT");
        Assert.Empty(_jobs.Views);
    }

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

    [Fact, UnitCase("FN-058-02", "UTCID02", "N", Pre = "Member classified NEEDS_ATTENTION for its current membership",
        Input = "request AI analysis", Return = "Facts sent to the AI carry the class and its reasons (no probability)")]
    public async Task FN058_02_UTCID02_AnalysisReceivesTheClassification()
    {
        var same = await QueueWithFlagForSameMembership();
        Assert.Equal(("NEEDS_ATTENTION", "Kỳ hội viên kết thúc sau 10 ngày."), (same.ModelClassification!.Result, Assert.Single(same.ModelClassification.Reasons)));
    }

    private async Task<MemberAssessmentFacts> QueueWithFlagForSameMembership()
    {
        var facts = new SameMembershipFacts();
        var store = new FakeFlagStore();
        store.Flags.Add(Flag(facts.Company, facts.Membership));
        await new QueueEngagementNarrativeCommandHandler(new TestActor(), _jobs, new FakePackagePolicy(), _wakeup, facts, store)
            .Handle(new QueueEngagementNarrativeCommand(TestData.Tenant, facts.Company, Guid.NewGuid()), default);
        return MemberAssessmentContract.Facts(_jobs.Prepared!);
    }

    [Fact, UnitCase("FN-058-02", "UTCID09", "B", Pre = "Latest classification belongs to an earlier membership of the company",
        Input = "request AI analysis", Return = "No classification sent")]
    public async Task FN058_02_UTCID09_ClassificationOfAnotherMembershipIsIgnored() =>
        Assert.Null((await QueueWithFlag(company => Flag(company, Guid.NewGuid()))).ModelClassification);

    private sealed class SameMembershipFacts : IEngagementAssessmentFacts
    {
        public Guid Company { get; } = Guid.NewGuid();
        public Guid Membership { get; } = Guid.NewGuid();
        public Task<MemberAssessmentFacts> ReadAsync(Guid tenant, Guid company, bool financialRead, Guid correlation, CancellationToken ct, DateTimeOffset? windowEnd = null) =>
            Task.FromResult(new MemberAssessmentFacts(tenant, company, Membership, "Công ty A", [], TestData.T0.AddDays(-30), TestData.T0, TestData.T0.AddDays(10), false,
                null, false, null, null, MemberAssessmentContract.Codes.Select(c => new MemberActivity(c, 0, null, true)).ToArray()));
    }
}
