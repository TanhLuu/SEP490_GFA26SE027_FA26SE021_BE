using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement;

// FN-058-07 Association engagement settings and training consent
public sealed class EngagementTenantSettingsTests
{
    private readonly FakeSettingsStore store = new();
    private readonly FixedClock clock = new(TestData.T0);

    private Task<EngagementTenantSettingsView> Update(TestActor actor, bool share, double? threshold, int version = 0) =>
        new UpdateEngagementSettingsCommandHandler(actor, store, clock).Handle(new(TestData.Tenant, new(share, threshold, version)), default);

    [Fact, UnitCase("FN-058-07", "UTCID01", "N", Pre = "Association never chose", Input = "read settings",
        Return = "Nothing shared, shared model's threshold, version 0")]
    public async Task FN058_07_UTCID01_DefaultsShareNothing()
    {
        var view = await new GetEngagementSettingsQueryHandler(new TestActor(), store).Handle(new(TestData.Tenant), default);
        Assert.Equal((false, (double?)null, 0), (view.ShareForTraining, view.Threshold, view.Version));
    }

    [Fact, UnitCase("FN-058-07", "UTCID04", "B", Pre = "Association admin", Input = "threshold 0.96 / 0.04",
        Return = "Rejected", Exception = "InsightsFailure 400 INVALID_ENGAGEMENT_THRESHOLD")]
    public async Task FN058_07_UTCID04_ThresholdOutOfRange()
    {
        await Expect.Failure(() => Update(new TestActor(), false, 0.96), 400, "INVALID_ENGAGEMENT_THRESHOLD");
        await Expect.Failure(() => Update(new TestActor(), false, 0.04), 400, "INVALID_ENGAGEMENT_THRESHOLD");
    }

    [Fact, UnitCase("FN-058-07", "UTCID02", "N", Pre = "Association threshold 0.30", Input = "evaluate members",
        Return = "The classifier is asked to use 0.30")]
    public async Task FN058_07_UTCID02_EvaluationUsesTheAssociationThreshold()
    {
        await Update(new TestActor(), false, 0.30);
        var facts = new FakeFacts();
        facts.Add([1, 0, 0, 0], [2, 0, 0, 0], TestData.T0.AddDays(40));
        var classifier = new FakeClassifier();
        await new EvaluateEngagementFlagsCommandHandler(new FakePackagePolicy(), new FakeRoster(facts.Members.Keys.Select(id => new EngagementMember(TestData.Tenant, id, Guid.NewGuid())).ToArray()),
            facts, classifier, new FakeFlagStore(), new FakeAlerts(), clock, store).Handle(new(TestData.Tenant), default);
        Assert.Equal(0.30, classifier.Threshold);
    }

    // History builders: one flag per observed day of a member with a term ending on `end`.
    private static readonly DateOnly End = new(2026, 9, 30);
    private static MemberEngagementFlag Flag(Guid tenant, Guid company, DateOnly day, DateOnly termEnd, bool renewed = false, int events = 0) => new()
    {
        FlagId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, MembershipId = company, PeriodDate = day, EvaluatedAt = TestData.T0,
        Classification = EngagementClassification.NORMAL,
        FeaturesJson = EngagementFlagJson.Write(new FlagFeatures(MemberAssessmentContract.Codes.Select((c, i) => new FlagActivity(c, i == 0 ? events : 0, 1)).ToArray(),
            4, termEnd.DayNumber - day.DayNumber, renewed))
    };

    [Fact, UnitCase("FN-058-07", "UTCID05", "B", Pre = "Term ended 20 days ago / no owner-paid outcome / observed only 5 days before",
        Input = "build training rows", Return = "Nothing: outcome not yet observable, undecidable or no usable observation")]
    public void FN058_07_UTCID05_UndecidableTermsAreLeftOut()
    {
        var tenant = Guid.NewGuid(); var c = Guid.NewGuid();
        var outcome = Outcome(tenant, c, 1);
        Assert.Empty(EngagementTrainingData.Build([Flag(tenant, c, End.AddDays(-30), End)], [outcome], End.AddDays(20)));
        Assert.Empty(EngagementTrainingData.Build([Flag(tenant, c, End.AddDays(-30), End)], [], End.AddDays(60)));
        Assert.Empty(EngagementTrainingData.Build([Flag(tenant, c, End.AddDays(-5), End)], [outcome], End.AddDays(60)));
    }

    [Fact, UnitCase("FN-058-07", "UTCID03", "A", Pre = "Association admin", Input = "read the pooled training data",
        Return = "Refused: Super Admin only", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_07_UTCID03_TrainingDataIsSuperAdminOnly() =>
        Expect.Failure(() => new GetEngagementTrainingDataQueryHandler(new TestActor(), store, new NoHistory(), clock, new NoOutcomes()).Handle(new(), default), 403, "FORBIDDEN");

    private static EngagementRenewalOutcome Outcome(Guid tenant, Guid company, int nonRenewal) => new(tenant, company, company,
        Guid.NewGuid(), new DateTimeOffset(End.AddYears(-1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
        new DateTimeOffset(End.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), nonRenewal);

    [Fact]
    public void TrainingExcludesDemoEvenWhenPaidOutcomeExists()
    {
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid();
        var flag = Flag(tenant, company, End.AddDays(-30), End);
        var features = EngagementFlagJson.Features(flag.FeaturesJson)!;
        flag.FeaturesJson = EngagementFlagJson.Write(features with { DemoHistory = true });
        Assert.Empty(EngagementTrainingData.Build([flag], [Outcome(tenant, company, 1)], End.AddDays(60)));
    }

    [Fact]
    public void MissingAnalysisDoesNotBecomeANonRenewalOutcome()
    {
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid();
        Assert.Empty(EngagementTrainingData.Build([Flag(tenant, company, End.AddDays(-30), End)], [], End.AddDays(60)));
    }

    [Fact]
    public void CompanyHasOneAnonymisedGroupAcrossAssociationsAndUsesOwnerLabels()
    {
        var one = Guid.NewGuid(); var two = Guid.NewGuid(); var company = Guid.NewGuid();
        var rows = EngagementTrainingData.Build([Flag(one, company, End.AddDays(-30), End), Flag(two, company, End.AddDays(-30), End)],
            [Outcome(one, company, 0), Outcome(two, company, 1)], End.AddDays(60));
        Assert.Equal(2, rows.Count);
        Assert.Single(rows.Select(r => r.CompanyKey).Distinct());
        Assert.Equal(new[] { 0, 1 }, rows.Select(r => r.NonRenewal).Order().ToArray());
        Assert.Contains("observed_on,outcome_source", EngagementTrainingData.Csv(rows));
    }

    private sealed class NoOutcomes : IEngagementRenewalOutcomes
    {
        public Task<IReadOnlyList<EngagementRenewalOutcome>> ReadAsync(Guid tenant, DateTimeOffset since, DateTimeOffset asOf, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EngagementRenewalOutcome>>([]);
    }

    private sealed class FakeSettingsStore : IEngagementTenantSettingsStore
    {
        private readonly Dictionary<Guid, EngagementTenantSettings> rows = new();
        public Task<EngagementTenantSettings?> FindAsync(Guid tenant, CancellationToken ct) => Task.FromResult(rows.GetValueOrDefault(tenant));
        public Task SaveAsync(EngagementTenantSettings settings, bool isNew, CancellationToken ct) { rows[settings.TenantId] = settings; return Task.CompletedTask; }
        public Task<IReadOnlyList<Guid>> SharingTenantsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Guid>>(rows.Values.Where(r => r.ShareForTraining).Select(r => r.TenantId).ToArray());
    }

    private sealed class NoHistory : IEngagementTrainingSource
    {
        public bool Read { get; private set; }
        public Task<IReadOnlyList<MemberEngagementFlag>> FlagsAsync(IReadOnlyList<Guid> tenants, DateOnly since, CancellationToken ct) { Read = true; return Task.FromResult<IReadOnlyList<MemberEngagementFlag>>([]); }
    }
}
