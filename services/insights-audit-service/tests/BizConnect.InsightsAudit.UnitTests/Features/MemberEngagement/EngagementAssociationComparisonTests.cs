using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

/// <summary>Each member is classified against its own association's average member, and the reasons say so.</summary>
public sealed class EngagementAssociationComparisonTests
{
    private static MemberSignals Signals(int? events, int? community, int? posts, int? connections, int? eventsOffered = null, int? communityOffered = null) =>
        new(Guid.NewGuid(), events, community, posts, connections, 0, 30, false, eventsOffered, communityOffered);

    [Fact]
    public void TheAverageMemberCountsOnlyMembersTheModelScores()
    {
        var averages = AssociationAverages.From([Signals(2, 1, 1, 0, 4, 2), Signals(0, 0, 0, 0, 4, 2), Signals(null, null, null, null)]);

        Assert.Equal(new AssociationAverages(2, 1, 4, 0.5, 2, 0.5, 2), averages);
        Assert.Null(AssociationAverages.From([Signals(null, null, null, null)]));
    }

    [Fact]
    public async Task EvaluationComparesEveryMemberWithTheAssociationAndKeepsTheComparison()
    {
        var facts = new FakeFacts();
        var quiet = facts.Add([0, 0, 0, 0], [1, 0, 0, 0], TestData.T0.AddDays(40));
        var busy = facts.Add([3, 2, 1, 0], [2, 2, 0, 0], TestData.T0.AddDays(40));
        facts.Offers[quiet] = (4, 2);
        facts.Offers[busy] = (4, 2);
        var classifier = new FakeClassifier();
        var store = new FakeFlagStore();

        await new EvaluateEngagementFlagsCommandHandler(new FakePackagePolicy(), new FakeRoster(
                new EngagementMember(TestData.Tenant, quiet, quiet), new EngagementMember(TestData.Tenant, busy, busy)),
            facts, classifier, store, new FakeAlerts(), new FixedClock(TestData.T0)).Handle(new(TestData.Tenant), default);

        var expected = new AssociationAverages(2, 1.5, 4, 1, 2, 0.5, 3);
        Assert.Equal(expected, Assert.Single(classifier.Associations));
        Assert.All(classifier.Seen, s => Assert.Equal((4, 2), (s.EventsOffered, s.CommunityOffered)));
        var kept = EngagementFlagJson.Features(store.Flags.Single(f => f.CompanyId == quiet).FeaturesJson)!;
        Assert.Equal(expected, kept.Association);
        Assert.Equal(4, kept.Activities.Single(a => a.Code == "EVENTS_ATTENDED").Offered);
        Assert.Null(kept.Activities.Single(a => a.Code == "B2B_POSTS_PUBLISHED").Offered);
    }

    [Fact]
    public async Task AMemberRefreshedAloneIsComparedWithTheLastEvaluationsAverage()
    {
        var facts = new FakeFacts();
        var member = facts.Add([0, 0, 0, 0], [1, 0, 0, 0], TestData.T0.AddDays(40));
        var store = new FakeFlagStore();
        var earlier = TestData.T0.AddHours(-1);
        var peers = new AssociationAverages(30, 1.2, 3, 0.8, 2, 0.6, 2.9);
        var evaluation = new EngagementEvaluation { EvaluationId = Guid.NewGuid(), TenantId = TestData.Tenant, PeriodDate = EngagementFlagRules.PeriodDate(earlier), EvaluatedAt = earlier };
        store.Evaluations.Add(evaluation);
        store.Flags.Add(new MemberEngagementFlag
        {
            FlagId = Guid.NewGuid(), EvaluationId = evaluation.EvaluationId, TenantId = TestData.Tenant, CompanyId = member, MembershipId = member,
            PeriodDate = evaluation.PeriodDate, Classification = EngagementClassification.NORMAL, Probability = 0.2m, EvaluatedAt = earlier,
            FeaturesJson = EngagementFlagJson.Write(new FlagFeatures([], 0, 40, false, Association: peers))
        });
        var classifier = new FakeClassifier();

        await new EngagementMemberRefresh(new FakePackagePolicy(), new FakeRoster(new EngagementMember(TestData.Tenant, member, member)),
            facts, classifier, store, new FakeAlerts(), new FixedClock(TestData.T0)).RefreshAsync(TestData.Tenant, member, default);

        Assert.Equal(peers, Assert.Single(classifier.Associations));
        var latest = store.Flags.Where(f => f.CompanyId == member).OrderByDescending(f => f.EvaluatedAt).First();
        Assert.Equal(peers, EngagementFlagJson.Features(latest.FeaturesJson)!.Association);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AMemberWithoutAnAverageUsesTheOneSavedOnItsPeersFlagsOrNone(bool peerCompared)
    {
        var facts = new FakeFacts();
        var member = facts.Add([0, 0, 0, 0], [1, 0, 0, 0], TestData.T0.AddDays(40));
        var peer = facts.Add([2, 1, 1, 0], [1, 0, 0, 0], TestData.T0.AddDays(40));
        var store = new FakeFlagStore();
        var earlier = TestData.T0.AddHours(-1);
        var evaluation = new EngagementEvaluation { EvaluationId = Guid.NewGuid(), TenantId = TestData.Tenant, PeriodDate = EngagementFlagRules.PeriodDate(earlier), EvaluatedAt = earlier };
        store.Evaluations.Add(evaluation);
        var saved = new AssociationAverages(30, 1.5, 4, 0.5, 2, 0.2, 2.2);
        MemberEngagementFlag Old(Guid company, AssociationAverages? association) => new()
        {
            FlagId = Guid.NewGuid(), EvaluationId = evaluation.EvaluationId, TenantId = TestData.Tenant, CompanyId = company, MembershipId = company,
            PeriodDate = evaluation.PeriodDate, Classification = EngagementClassification.NORMAL, Probability = 0.2m, EvaluatedAt = earlier,
            FeaturesJson = EngagementFlagJson.Write(new FlagFeatures([new("EVENTS_ATTENDED", 0, 0), new("COMMUNITY_PARTICIPATIONS", 0, 0),
                new("B2B_POSTS_PUBLISHED", 0, 0), new("B2B_CONNECTIONS_MADE", 0, 0)], 0, 40, false, Association: association))
        };
        store.Flags.Add(Old(member, null));
        store.Flags.Add(Old(peer, peerCompared ? saved : null));
        var classifier = new FakeClassifier();

        await new EngagementMemberRefresh(new FakePackagePolicy(), new FakeRoster(new EngagementMember(TestData.Tenant, member, member),
                new EngagementMember(TestData.Tenant, peer, peer)),
            facts, classifier, store, new FakeAlerts(), new FixedClock(TestData.T0)).RefreshAsync(TestData.Tenant, member, default);

        Assert.Equal(peerCompared ? saved : null, Assert.Single(classifier.Associations));
    }

    private static readonly FlagFeatures Compared = new(
        [new("EVENTS_ATTENDED", 0, 1, 2), new("COMMUNITY_PARTICIPATIONS", 1, 0, 3), new("B2B_POSTS_PUBLISHED", 0, 0), new("B2B_CONNECTIONS_MADE", 1, 0)],
        1, 40, false, Association: new AssociationAverages(25, 1.25, 2, 2, 3, 1.5, 4.75));

    [Theory]
    [InlineData("events_attended", "Tham dự 0/2 sự kiện mở cho hội viên trong 30 ngày qua (trung bình hiệp hội 1,25/2).")]
    [InlineData("community_participations", "Tham gia 1/3 khảo sát/biểu quyết trong 30 ngày qua (trung bình hiệp hội 2/3).")]
    [InlineData("b2b_vs_association", "1 bài đăng và kết nối giao thương trong 30 ngày qua (trung bình hiệp hội 1,5).")]
    [InlineData("activity_vs_association", "Tổng 2 lượt hoạt động trong 30 ngày qua (trung bình hiệp hội 4,75 lượt).")]
    public void ReasonsQuoteWhatTheMemberWasComparedWith(string feature, string text) =>
        Assert.Equal(text, EngagementFlagText.Reason(new(feature, "RAISES", 0.1), Compared)!.Text);

    [Theory]
    [InlineData("RAISES", "Kỳ hội viên sắp kết thúc: còn 40 ngày.")]
    [InlineData("LOWERS", "Kỳ hội viên còn 40 ngày mới kết thúc.")]
    public void TheTermEndReadsInTheDirectionOfItsEffect(string effect, string text)
    {
        Assert.Equal(text, EngagementFlagText.Reason(new("months_to_term_end", effect, 0.1), Compared)!.Text);
        Assert.Null(EngagementFlagText.Reason(new("months_to_term_end", effect, 0.1), Compared with { DaysToTermEnd = null }));
    }

    [Theory]
    [InlineData(0, 0, "Không có hoạt động nào trong cả 60 ngày qua.")]
    [InlineData(3, 0, "Hoạt động giảm: 30 ngày trước 3 lượt, 30 ngày qua 0 lượt.")]
    [InlineData(1, 2, "Hoạt động giữ hoặc tăng: 30 ngày trước 1 lượt, 30 ngày qua 2 lượt.")]
    public void AMemberWithoutAnyActivityIsNotSaidToKeepItUp(int previous, int current, string text) =>
        Assert.Equal(text, EngagementFlagText.Reason(new("activity_change", "RAISES", 0.1),
            Compared with { Activities = [new("EVENTS_ATTENDED", current, 0, 2)], PreviousTotal = previous })!.Text);

    [Fact]
    public void FlagsFromBeforeTheComparisonKeepTheirPlainReasons()
    {
        var plain = Compared with { Association = null };

        Assert.Equal("0 sự kiện đã tham dự trong 30 ngày qua.", EngagementFlagText.Reason(new("events_attended", "RAISES", 0.1), plain)!.Text);
        Assert.Null(EngagementFlagText.Reason(new("activity_vs_association", "RAISES", 0.1), plain));
    }

    [Fact]
    public void TrainingDataCarriesTheComparison()
    {
        var csv = EngagementTrainingData.Csv([
            new("k1", 0, 1, 0, 1, 2, 30, 1, new DateOnly(2026, 10, 1), 2, 3, new AssociationAverages(25, 1.25, 2, 2, 3, 1.5, 4.75)),
            new("k2", 1, null, 0, 0, 1, 30, 0, new DateOnly(2026, 10, 1))]);

        var lines = csv.TrimEnd('\n').Split('\n');
        Assert.Equal(EngagementTrainingData.Header, lines[0]);
        Assert.Equal(19, lines[0].Split(',').Length);
        Assert.EndsWith(",PAID_MEMBERSHIP_TERMS_V1,2,3,25,1.25,2,2,3,1.5,4.75", lines[1]);
        Assert.EndsWith(",PAID_MEMBERSHIP_TERMS_V1,,,,,,,,,", lines[2]);
    }
}
