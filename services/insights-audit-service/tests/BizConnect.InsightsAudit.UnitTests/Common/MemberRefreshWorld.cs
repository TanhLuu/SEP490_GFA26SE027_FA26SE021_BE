using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.UnitTests.Common;

/// <summary>
/// An association evaluated an hour before <see cref="TestData.T0"/> with two members flagged NORMAL: a quiet member
/// whose term ends in ten days and an active member.
/// </summary>
public sealed class MemberRefreshWorld
{
    public FakePackagePolicy Policy { get; } = new();
    public FakeFacts Facts { get; } = new();
    public FakeClassifier Classifier { get; } = new();
    public FakeFlagStore Store { get; } = new();
    public FakeAlerts Alerts { get; } = new();
    public FixedClock Clock { get; } = new(TestData.T0);
    public FakeScheduleStore Schedule { get; } = new();
    public EngagementEvaluation Evaluation { get; }
    public Guid Quiet { get; }
    public Guid Active { get; }
    public static readonly DateTimeOffset EvaluatedAt = TestData.T0.AddHours(-1);

    public MemberRefreshWorld()
    {
        Quiet = Facts.Add([0, 0, 0, 0], [3, 2, 1, 0], TestData.T0.AddDays(10));
        Active = Facts.Add([2, 1, 1, 1], [1, 1, 0, 0], TestData.T0.AddDays(200));
        Evaluation = new EngagementEvaluation
        {
            EvaluationId = Guid.NewGuid(), TenantId = TestData.Tenant, PeriodDate = EngagementFlagRules.PeriodDate(EvaluatedAt), EvaluatedAt = EvaluatedAt
        };
        Store.Evaluations.Add(Evaluation);
        Store.Flags.Add(Flag(Quiet));
        Store.Flags.Add(Flag(Active));
    }

    private MemberEngagementFlag Flag(Guid company) => new()
    {
        FlagId = Guid.NewGuid(), EvaluationId = Evaluation.EvaluationId, TenantId = TestData.Tenant, CompanyId = company, MembershipId = company,
        PeriodDate = EngagementFlagRules.PeriodDate(EvaluatedAt), Classification = EngagementClassification.NORMAL, Probability = 0.2m, EvaluatedAt = EvaluatedAt
    };

    /// <summary>The single-member refresh over the given roster (both members by default).</summary>
    public EngagementMemberRefresh Refresher(params Guid[] roster) =>
        new(Policy, new FakeRoster((roster.Length == 0 ? [Quiet, Active] : roster).Select(id => new EngagementMember(TestData.Tenant, id, id)).ToArray()),
            Facts, Classifier, Store, Alerts, Clock, Schedule);

    public MemberEngagementFlag Latest(Guid company) =>
        Store.Flags.Where(f => f.CompanyId == company).OrderByDescending(f => f.PeriodDate).ThenByDescending(f => f.EvaluatedAt).First();
}
