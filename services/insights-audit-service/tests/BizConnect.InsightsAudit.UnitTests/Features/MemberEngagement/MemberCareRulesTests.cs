using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

/// <summary>The points the AI puts into words: what stands out about this member, and which real activity to invite them to.</summary>
[Trait("Scope", "Core")]
public sealed class MemberCareRulesTests
{
    private static readonly OpenActivity Workshop = new("EVENT", "Tập huấn “bán hàng”\n trên mạng", TestData.T0.AddDays(7));
    private static readonly OpenActivity Survey = new("SURVEY", "Nhu cầu đào tạo", TestData.T0.AddDays(3));

    /// <summary>Counts are (events, community, posts, connections); events and community had one more chance than used.</summary>
    private static MemberCare Build(int[] now, int[]? before, OpenActivity[]? open = null, int endsInDays = 200, bool renewed = false, int joinedDaysAgo = 300, int? overdue = null)
    {
        var codes = MemberAssessmentContract.Codes;
        var facts = new MemberAssessmentFacts(TestData.Tenant, Guid.NewGuid(), Guid.NewGuid(), "Công ty A", ["Dệt may"], TestData.T0.AddDays(-30), TestData.T0,
            TestData.T0.AddDays(endsInDays), renewed, 0, overdue is not null, overdue, null,
            codes.Select((code, i) => new MemberActivity(code, now[i], i < 2 ? now[i] + 1 : null, true)).ToArray(), JoinedAt: TestData.T0.AddDays(-joinedDaysAgo));
        var history = before is null ? null : new FlagFeatures(codes.Select((code, i) => new FlagActivity(code, now[i], before[i])).ToArray(), before.Sum(), endsInDays, renewed);
        return MemberCareRules.Build(facts, history, open ?? [], TestData.T0);
    }

    [Trait("Type", "N")]
    [Fact]
    public void ActivityThatStoppedComesFirstAndNamesTheOpenActivity()
    {
        var care = Build([0, 0, 2, 1], [3, 1, 2, 1], [Workshop, Survey]);

        Assert.Equal(["EVENTS", "COMMUNITY"], care.Focus.Select(f => f.Topic));
        Assert.Equal("tháng trước dự 3 sự kiện nhưng 30 ngày qua không dự sự kiện nào", care.Focus[0].Situation);
        Assert.Equal("Tập huấn bán hàng trên mạng", care.Focus[0].Occasion);
        Assert.Contains("“Tập huấn bán hàng trên mạng” ngày " + TestData.T0.AddDays(7).ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy"), care.Focus[0].Action);
        Assert.StartsWith("Nhắc hội viên trả lời khảo sát “Nhu cầu đào tạo” trước ngày", care.Focus[1].Action);
        Assert.Contains("vẫn giao thương nhưng không góp mặt", care.Insights[0]);
        Assert.Contains("đã dừng lại", care.Insights[1]);
    }

    [Trait("Type", "N")]
    [Fact]
    public void TwoMembersInDifferentSituationsGetDifferentPoints()
    {
        var trader = Build([0, 1, 3, 2], [2, 1, 1, 2], [Workshop]);
        var guest = Build([3, 1, 0, 0], [1, 1, 2, 0], [Workshop]);

        Assert.Empty(trader.Focus.Select(f => f.Action).Intersect(guest.Focus.Select(f => f.Action)));
        Assert.Empty(trader.Insights.Intersect(guest.Insights));
    }

    [Trait("Type", "B")]
    [Theory]
    [InlineData(30, false, true)]
    [InlineData(31, false, false)]
    [InlineData(30, true, false)]
    public void RenewalLeadsOnlyInTheLastThirtyDaysOfATermNotRenewed(int days, bool renewed, bool first)
    {
        var care = Build([0, 0, 0, 0], [1, 1, 1, 1], endsInDays: days, renewed: renewed);

        Assert.Equal(first, care.Focus[0].Topic == "MEMBERSHIP_ENDING");
        Assert.Equal(MemberCareRules.MaxFocus, care.Focus.Count);
    }

    [Trait("Type", "N")]
    [Fact]
    public void MemberWithNothingFallingIsThankedInsteadOfCorrected()
    {
        var care = Build([2, 2, 1, 1], [2, 1, 1, 1]);

        Assert.Equal("KEEP", Assert.Single(care.Focus).Topic);
        Assert.StartsWith("Hội viên đang tích cực hơn tháng trước", Assert.Single(care.Insights));
    }

    [Trait("Type", "B")]
    [Fact]
    public void MemberWithNothingMeasuredIsInvitedAndNotAskedToShareExperience()
    {
        var facts = new MemberAssessmentFacts(TestData.Tenant, Guid.NewGuid(), Guid.NewGuid(), null, [], TestData.T0.AddDays(-30), TestData.T0, null, false, null, false, null, null,
            MemberAssessmentContract.Codes.Select(code => new MemberActivity(code, 0, 0, false)).ToArray());

        var focus = Assert.Single(MemberCareRules.Build(facts, null, [Workshop], TestData.T0).Focus);

        Assert.StartsWith("Gửi lời mời riêng dự sự kiện", focus.Action);
        Assert.Equal("30 ngày qua chưa ghi nhận hoạt động nào của hội viên", focus.Situation);
    }

    [Trait("Type", "N")]
    [Fact]
    public void NewMemberIsWelcomedAndNotBlamedForNotTrading()
    {
        var care = Build([0, 0, 0, 0], null, joinedDaysAgo: 10);

        Assert.Equal("NEW_MEMBER", care.Focus[0].Topic);
        Assert.DoesNotContain(care.Focus, f => f.Topic.StartsWith("B2B"));
    }

    [Trait("Type", "B")]
    [Fact]
    public void WithoutLastMonthNothingIsComparedWithIt()
    {
        var care = Build([0, 0, 0, 0], null);

        Assert.DoesNotContain(care.Focus.Select(f => f.Situation).Concat(care.Insights), text => text.Contains("tháng trước") || text.Contains("hai tháng"));
    }

    [Trait("Type", "B")]
    [Theory]
    [InlineData(0, false)]
    [InlineData(2, true)]
    public void OverdueInvoiceIsAPointOnlyWhenThereIsOne(int overdue, bool expected) =>
        Assert.Equal(expected, Build([1, 1, 1, 1], [1, 1, 1, 1], overdue: overdue).Focus.Any(f => f.Topic == "OVERDUE_INVOICE"));
}
