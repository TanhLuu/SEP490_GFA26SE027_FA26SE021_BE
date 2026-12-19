using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetMemberCareActions;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

public sealed class CareActionRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 3, 0, 0, TimeSpan.Zero); // 10:00 in Vietnam
    private static OpenItem Item(string title, int closesInDays, int? startsInDays = null) =>
        new(Guid.NewGuid(), title, startsInDays is { } s ? Now.AddDays(s) : null, Now.AddDays(closesInDays));
    private static MemberOpportunities Open(MemberTerm? term = null, OpenItem[]? events = null, OpenItem[]? surveys = null, OpenItem[]? votes = null,
        int own = 1, params PeerNeed[] peers) => new(term ?? new(Now.AddDays(200), false), new(events ?? [], surveys ?? [], votes ?? []), new(own, peers));

    private static MemberEngagementFlag Flag(EngagementClassification classification, int?[] current, int previous, params (string Code, string Text)[] reasons) => new()
    {
        FlagId = Guid.NewGuid(), TenantId = TestData.Tenant, Classification = classification, EvaluatedAt = Now,
        FeaturesJson = EngagementFlagJson.Write(new FlagFeatures(MemberAssessmentContract.Codes.Select((c, i) => new FlagActivity(c, current[i], 0)).ToArray(), previous, 200, false)),
        ReasonsJson = EngagementFlagJson.Write(reasons.Select(r => new FlagReason(r.Code, "RAISES", r.Text)).ToArray())
    };
    private static MemberEngagementFlag Attention(params (string, string)[] reasons) => Flag(EngagementClassification.NEEDS_ATTENTION, [0, 0, 0, 0], 4, reasons);
    private static string[] Codes(IReadOnlyList<CareAction> actions) => actions.Select(a => a.Code).ToArray();

    [Fact]
    public void ActionsNameTheRealRecordItsDateAndWhatTheMemberHasNotDone()
    {
        var seminar = Item("Hội thảo xuất khẩu", 5, startsInDays: 7);
        var actions = CareActionRules.Build(null, Open(events: [seminar], surveys: [Item("Khảo sát nhu cầu", 3)], votes: [Item("Bầu ban chấp hành", 2)],
            peers: new PeerNeed(Guid.NewGuid(), "Cần mua bao bì", "BUY", "Công ty Minh Phát", "Bao bì")), Now);

        Assert.Equal(["VOTE", "EVENT", "SURVEY", "TRADE_MATCH"], Codes(actions));
        var invite = actions[1];
        Assert.Equal((seminar.Id, "Mời tham dự “Hội thảo xuất khẩu”"), (invite.TargetId, invite.Title));
        Assert.Equal("Bắt đầu lúc 10:00 26/12/2026; doanh nghiệp chưa đăng ký. Hạn đăng ký: 10:00 24/12/2026.", invite.Detail);
        Assert.Equal("Công ty Minh Phát đang đăng trong hiệp hội, cùng ngành Bao bì.", actions[3].Detail);
        Assert.All(actions, a => Assert.Null(a.Because));
    }

    [Fact]
    public void AnActionThatAnswersTheMembersStrongestReasonComesFirst()
    {
        var open = Open(events: [Item("Hội thảo", 5, 7)], surveys: [Item("Khảo sát", 3)], votes: [Item("Biểu quyết", 2)]);

        var byEvents = CareActionRules.Build(Attention(("events_attended", "Tham dự 0/2 sự kiện.")), open, Now);
        var bySurveys = CareActionRules.Build(Attention(("community_participations", "Tham gia 0/3 khảo sát.")), open, Now);

        Assert.Equal(("EVENT", "Tham dự 0/2 sự kiện."), (byEvents[0].Code, byEvents[0].Because));
        Assert.Equal(("VOTE", "Tham gia 0/3 khảo sát."), (bySurveys[0].Code, bySurveys[0].Because));
        Assert.Null(bySurveys.Single(a => a.Code == "EVENT").Because);
    }

    [Theory]
    [InlineData(10, false, "Kỳ hội viên kết thúc ngày 29/12/2026 (còn 10 ngày), chưa gia hạn.")]
    [InlineData(9.4, false, "Kỳ hội viên kết thúc ngày 28/12/2026 (còn 10 ngày), chưa gia hạn.")]
    [InlineData(0.2, false, "Kỳ hội viên kết thúc ngày 19/12/2026 (hôm nay), chưa gia hạn.")]
    [InlineData(61, false, null)]
    [InlineData(10, true, null)]
    [InlineData(-1, false, "Kỳ hội viên đã kết thúc ngày 18/12/2026, chưa gia hạn.")]
    [InlineData(-1, true, null)]
    public void RenewalIsRaisedOnlyForATermEndingSoonThatIsNotRenewed(double days, bool renewed, string? detail)
    {
        var actions = CareActionRules.Build(null, Open(new MemberTerm(Now.AddDays(days), renewed), votes: [Item("Biểu quyết", 2)]), Now);

        Assert.Equal(detail, actions.SingleOrDefault(a => a.Code == "RENEWAL")?.Detail);
        if (detail is not null) Assert.Equal("RENEWAL", actions[0].Code);
    }

    [Fact]
    public void OnlyAFlaggedMemberWhoseActivityStoppedOrFellIsCalled()
    {
        Assert.Equal("30 ngày qua có 0 lượt hoạt động, 30 ngày trước đó có 4 lượt.", CareActionRules.Build(Attention(), Open(), Now).Single(a => a.Code == "CONTACT").Detail);
        Assert.DoesNotContain("CONTACT", Codes(CareActionRules.Build(Flag(EngagementClassification.NORMAL, [0, 0, 0, 0], 4), Open(), Now)));
        Assert.DoesNotContain("CONTACT", Codes(CareActionRules.Build(Flag(EngagementClassification.NEEDS_ATTENTION, [3, 2, 0, 0], 4), Open(), Now)));
    }

    [Fact]
    public void TradeIsNotSuggestedWhenThePackageHasNoTradeAccess()
    {
        var open = Open(own: 0, peers: new PeerNeed(Guid.NewGuid(), "Cần mua gạo", "BUY", null, "Thực phẩm"));

        Assert.Empty(CareActionRules.Build(Flag(EngagementClassification.NORMAL, [1, 1, null, null], 0), open, Now));
        Assert.Equal(["TRADE_MATCH", "TRADE_POST"], Codes(CareActionRules.Build(Flag(EngagementClassification.NORMAL, [1, 1, 0, 0], 0), open, Now)));
    }

    [Fact]
    public void AtMostFiveActionsAreListedWithNoKindCrowdingOutTheOthers()
    {
        OpenItem[] many = [Item("A", 1, 2), Item("B", 2, 3), Item("C", 3, 4)];
        var actions = CareActionRules.Build(Attention(), Open(new MemberTerm(Now.AddDays(5), false), many, many, many), Now);

        Assert.Equal(CareActionRules.MaxActions, actions.Count);
        Assert.Equal(["RENEWAL", "CONTACT", "VOTE", "EVENT", "VOTE"], Codes(actions));
    }

    [Fact]
    public void NothingOpenMeansNoActionRatherThanAGenericOne() =>
        Assert.Empty(CareActionRules.Build(Flag(EngagementClassification.NORMAL, [1, 1, 1, 0], 2), Open(), Now));

    private sealed class FakeOpportunities(MemberOpportunities open) : IMemberOpportunities
    {
        public Task<MemberOpportunities> ReadAsync(Guid tenant, Guid company, CancellationToken ct) => Task.FromResult(open);
    }

    private static Task<MemberCareActionsView> Ask(Guid company, MemberOpportunities open, TestActor? actor = null, FakePackagePolicy? policy = null, FakeFlagStore? store = null, EngagementMember? member = null) =>
        new GetMemberCareActionsQueryHandler(actor ?? new TestActor(), policy ?? new FakePackagePolicy(), new FakeRoster(member ?? new(TestData.Tenant, company, company)),
            store ?? new FakeFlagStore(), new FakeOpportunities(open), new FixedClock(Now)).Handle(new(TestData.Tenant, company), default);

    [Fact]
    public async Task ASourceThatCannotBeReadIsNamedAndItsActionsLeftOut()
    {
        var company = Guid.NewGuid();
        var view = await Ask(company, new(new MemberTerm(Now.AddDays(5), false), null, null));

        Assert.Equal(["COMMUNITY", "B2B"], view.Unavailable);
        Assert.Equal(["RENEWAL"], Codes(view.Items));
    }

    [Fact]
    public async Task OnlyMemberSupportStaffOfTheAssociationCanAsk()
    {
        var company = Guid.NewGuid();
        Assert.Equal(InsightsFailureKind.Forbidden, (await Assert.ThrowsAsync<InsightsFailure>(() => Ask(company, Open(), new TestActor { TenantId = Guid.NewGuid() }))).Kind);
        Assert.Equal(InsightsFailureKind.Forbidden, (await Assert.ThrowsAsync<InsightsFailure>(() => Ask(company, Open(), new TestActor { Permissions = new HashSet<string>() }))).Kind);
        Assert.Equal("PACKAGE_CAPABILITY_DISABLED", (await Assert.ThrowsAsync<InsightsFailure>(() => Ask(company, Open(), policy: new FakePackagePolicy { Disabled = "ADVANCED_ANALYTICS" }))).Code);
        Assert.Equal("MEMBERSHIP_NOT_FOUND", (await Assert.ThrowsAsync<InsightsFailure>(() => Ask(company, Open(), member: new(TestData.Tenant, Guid.NewGuid(), Guid.NewGuid())))).Code);
    }
}
