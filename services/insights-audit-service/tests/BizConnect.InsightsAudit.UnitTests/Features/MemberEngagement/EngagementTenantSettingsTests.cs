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

// FN-058-07 Association classification settings and the shared model's training data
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

    [Fact, UnitCase("FN-058-07", "UTCID02", "N", Pre = "Association admin", Input = "share = yes, threshold 0.357",
        Return = "Stored as 0.36 with version 1")]
    public async Task FN058_07_UTCID02_AdminSharesAndSetsThreshold()
    {
        var view = await Update(new TestActor(), true, 0.357);
        Assert.Equal((true, (double?)0.36, 1), (view.ShareForTraining, view.Threshold, view.Version));
    }

    [Fact, UnitCase("FN-058-07", "UTCID03", "A", Pre = "Custom-role staff with report access", Input = "change the settings",
        Return = "Refused: the association administrator decides", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_07_UTCID03_StaffCannotDecide() =>
        Expect.Failure(() => Update(new TestActor { Role = "CUSTOM", Permissions = new HashSet<string> { "INSIGHTS_REPORT_READ" } }, true, null), 403, "FORBIDDEN");

    [Fact, UnitCase("FN-058-07", "UTCID04", "B", Pre = "Association admin", Input = "threshold 0.96 / 0.04",
        Return = "Rejected", Exception = "InsightsFailure 400 INVALID_ENGAGEMENT_THRESHOLD")]
    public async Task FN058_07_UTCID04_ThresholdOutOfRange()
    {
        await Expect.Failure(() => Update(new TestActor(), false, 0.96), 400, "INVALID_ENGAGEMENT_THRESHOLD");
        await Expect.Failure(() => Update(new TestActor(), false, 0.04), 400, "INVALID_ENGAGEMENT_THRESHOLD");
    }

    [Fact, UnitCase("FN-058-07", "UTCID05", "A", Pre = "Settings already at version 1", Input = "change with version 0",
        Return = "Refused", Exception = "InsightsFailure 409 ENGAGEMENT_SETTINGS_CONFLICT")]
    public async Task FN058_07_UTCID05_StaleVersion()
    {
        await Update(new TestActor(), true, null);
        await Expect.Failure(() => Update(new TestActor(), false, null, 0), 409, "ENGAGEMENT_SETTINGS_CONFLICT");
    }

    [Fact, UnitCase("FN-058-07", "UTCID06", "N", Pre = "Association threshold 0.30", Input = "evaluate members",
        Return = "The classifier is asked to use 0.30")]
    public async Task FN058_07_UTCID06_EvaluationUsesTheAssociationThreshold()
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

    [Fact, UnitCase("FN-058-07", "UTCID07", "N", Pre = "Member A renewed (term moved a year later); member B left (absent after its term end); term ended 40+ days ago",
        Input = "build training rows", Return = "A labelled 0, B labelled 1, observed 30 days before the end; companies hashed")]
    public void FN058_07_UTCID07_OutcomesAreLabelledFromHistory()
    {
        var tenant = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var flags = new[]
        {
            Flag(tenant, a, End.AddDays(-30), End, events: 3), Flag(tenant, a, End.AddDays(10), End.AddYears(1)),
            Flag(tenant, b, End.AddDays(-30), End),
        };
        var rows = EngagementTrainingData.Build(flags, [(tenant, End.AddDays(-30)), (tenant, End.AddDays(10))], End.AddDays(45));
        var csv = EngagementTrainingData.Csv(rows);
        Assert.Equal([(3, 0), (0, 1)], rows.OrderBy(r => r.NonRenewal).Select(r => (r.EventsAttended ?? -1, r.NonRenewal)));
        Assert.All(rows, r => Assert.Equal(30, r.DaysToTermEnd));
        Assert.DoesNotContain(a.ToString(), csv);
        Assert.StartsWith(EngagementTrainingData.Header, csv);
    }

    [Fact, UnitCase("FN-058-07", "UTCID08", "B", Pre = "Term ended 20 days ago / no evaluation after the end / observed only 5 days before",
        Input = "build training rows", Return = "Nothing: outcome not yet observable, undecidable or no usable observation")]
    public void FN058_07_UTCID08_UndecidableTermsAreLeftOut()
    {
        var tenant = Guid.NewGuid(); var c = Guid.NewGuid();
        Assert.Empty(EngagementTrainingData.Build([Flag(tenant, c, End.AddDays(-30), End)], [(tenant, End.AddDays(10))], End.AddDays(20)));
        Assert.Empty(EngagementTrainingData.Build([Flag(tenant, c, End.AddDays(-30), End)], [(tenant, End.AddDays(-30))], End.AddDays(60)));
        Assert.Empty(EngagementTrainingData.Build([Flag(tenant, c, End.AddDays(-5), End)], [(tenant, End.AddDays(10))], End.AddDays(60)));
    }

    [Fact, UnitCase("FN-058-07", "UTCID09", "B", Pre = "Daily flags whose rounded term end differs by one day", Input = "build training rows",
        Return = "One row for the term")]
    public void FN058_07_UTCID09_OneRowPerTerm()
    {
        var tenant = Guid.NewGuid(); var c = Guid.NewGuid();
        var flags = new[] { Flag(tenant, c, End.AddDays(-31), End), Flag(tenant, c, End.AddDays(-30), End.AddDays(1)), Flag(tenant, c, End.AddDays(-29), End) };
        Assert.Single(EngagementTrainingData.Build(flags, [(tenant, End.AddDays(12))], End.AddDays(60)));
    }

    [Fact, UnitCase("FN-058-07", "UTCID10", "A", Pre = "Association admin", Input = "read the pooled training data",
        Return = "Refused: Super Admin only", Exception = "InsightsFailure 403 FORBIDDEN")]
    public Task FN058_07_UTCID10_TrainingDataIsSuperAdminOnly() =>
        Expect.Failure(() => new GetEngagementTrainingDataQueryHandler(new TestActor(), store, new NoHistory(), clock).Handle(new(), default), 403, "FORBIDDEN");

    [Fact, UnitCase("FN-058-07", "UTCID11", "N", Pre = "No association agreed to share", Input = "Super Admin reads the pooled training data",
        Return = "Empty data set with the CSV header only; history not read")]
    public async Task FN058_07_UTCID11_OnlyConsentingAssociations()
    {
        var history = new NoHistory();
        var data = await new GetEngagementTrainingDataQueryHandler(TestActor.SuperAdmin(), store, history, clock).Handle(new(), default);
        Assert.Equal((0, 0, false), (data.Rows, data.Associations, history.Read));
        Assert.Equal(EngagementTrainingData.Header, data.Csv.Trim());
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
        public Task<IReadOnlyList<(Guid TenantId, DateOnly Day)>> EvaluationDaysAsync(IReadOnlyList<Guid> tenants, DateOnly since, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<(Guid, DateOnly)>>([]);
    }
}
