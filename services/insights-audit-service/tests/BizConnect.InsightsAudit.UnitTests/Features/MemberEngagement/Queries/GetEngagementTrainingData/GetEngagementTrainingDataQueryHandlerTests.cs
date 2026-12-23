using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries.GetEngagementTrainingData;

/// <summary>
/// Training data for the shared model comes only from associations that agreed to share. Rows are genuine observations
/// about thirty days before a paid term ended, labelled once that term is at least thirty days old, with anonymous
/// company keys. Demo history is left out. Only a Super Admin may export it.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetEngagementTrainingDataQueryHandlerTests
{
    // Today is 2026-11-01 in Vietnam.
    private static readonly DateOnly ObservedOn = new(2026, 8, 2);
    private static readonly DateTimeOffset TermEnd = new(2026, 9, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly Guid _sharing = Guid.NewGuid(), _private = Guid.NewGuid();
    private readonly FakeSettingsStore _settings = new();
    private readonly History _history = new();
    private readonly Outcomes _outcomes = new();

    private sealed class History : IEngagementTrainingSource
    {
        public List<MemberEngagementFlag> Flags { get; } = [];
        public IReadOnlyList<Guid>? Tenants { get; private set; }
        public Task<IReadOnlyList<MemberEngagementFlag>> FlagsAsync(IReadOnlyList<Guid> tenants, DateOnly since, CancellationToken ct)
        {
            Tenants = tenants;
            return Task.FromResult<IReadOnlyList<MemberEngagementFlag>>(Flags.Where(f => tenants.Contains(f.TenantId)).ToArray());
        }
    }

    private sealed class Outcomes : IEngagementRenewalOutcomes
    {
        public List<EngagementRenewalOutcome> Terms { get; } = [];
        public List<Guid> Asked { get; } = [];
        public Task<IReadOnlyList<EngagementRenewalOutcome>> ReadAsync(Guid tenant, DateTimeOffset since, DateTimeOffset asOf, CancellationToken ct)
        {
            Asked.Add(tenant);
            return Task.FromResult<IReadOnlyList<EngagementRenewalOutcome>>(Terms.Where(t => t.TenantId == tenant).ToArray());
        }
    }

    private Task<EngagementTrainingDataView> Get(TestActor? actor = null) =>
        new GetEngagementTrainingDataQueryHandler(actor ?? TestActor.SuperAdmin(), _settings, _history, new FixedClock(TestData.T0), _outcomes)
            .Handle(new GetEngagementTrainingDataQuery(), default);

    private void Consent(Guid tenant, bool share) =>
        _settings.Rows[tenant] = new EngagementTenantSettings { TenantId = tenant, ShareForTraining = share, Version = 1 };

    private static MemberEngagementFlag Flag(Guid tenant, Guid company, DateOnly day, int daysToTermEnd, bool renewed = false, bool demo = false) => new()
    {
        FlagId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, MembershipId = company, PeriodDate = day, EvaluatedAt = TestData.T0,
        Classification = EngagementClassification.NORMAL,
        FeaturesJson = EngagementFlagJson.Write(new FlagFeatures(
            MemberAssessmentContract.Codes.Select((code, i) => new FlagActivity(code, i == 0 ? 1 : 0, 1)).ToArray(), 4, daysToTermEnd, renewed, DemoHistory: demo))
    };

    private static EngagementRenewalOutcome Term(Guid tenant, Guid company, DateTimeOffset endsAt, int nonRenewal) =>
        new(tenant, company, company, Guid.NewGuid(), endsAt.AddYears(-1), endsAt, nonRenewal);

    [Trait("Type", "A")]
    [Fact]
    public async Task OnlyTheSuperAdminExportsTrainingData()
    {
        Consent(_sharing, true);

        await Expect.Failure(() => Get(new TestActor()), 403, "FORBIDDEN");

        Assert.Null(_history.Tenants);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task NothingIsReadWithoutConsent()
    {
        // One association declined; another never chose and so shares nothing by default.
        Consent(_private, false);

        var data = await Get();

        Assert.Equal((0, 0, EngagementTrainingData.Header + "\n"), (data.Rows, data.Associations, data.Csv));
        Assert.Null(_history.Tenants);
        Assert.Empty(_outcomes.Asked);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task LabelsMatureObservationsOfConsentingAssociationsOnly()
    {
        Consent(_sharing, true);
        Consent(_private, false);
        Guid left = Guid.NewGuid(), renewed = Guid.NewGuid(), demo = Guid.NewGuid(), recent = Guid.NewGuid();
        _history.Flags.AddRange([
            Flag(_sharing, left, ObservedOn, 30),
            // Already renewed when observed: says nothing about the renewal decision.
            Flag(_sharing, renewed, ObservedOn, 30, renewed: true),
            Flag(_sharing, demo, ObservedOn, 30, demo: true),
            // Observed less than 45 days ago: its term outcome is not known yet.
            Flag(_sharing, recent, new DateOnly(2026, 10, 20), 30),
            Flag(_private, Guid.NewGuid(), ObservedOn, 30)
        ]);
        _outcomes.Terms.AddRange([Term(_sharing, left, TermEnd, 1), Term(_sharing, renewed, TermEnd, 0)]);

        var data = await Get();

        Assert.Equal((1, 1, 1, 1), (data.Rows, data.Companies, data.NonRenewals, data.Associations));
        Assert.Equal((1, 1, 1), (data.ExcludedDemoObservations, data.PendingObservations, data.ObservationDates));
        Assert.Equal(_sharing, Assert.Single(_history.Tenants!));
        Assert.Equal(_sharing, Assert.Single(_outcomes.Asked));
        var row = data.Csv!.Split('\n')[1];
        // An anonymous 16-character key stands in for the company.
        Assert.Matches("^[0-9a-f]{16},1,0,0,0,4,30,1,2026-08-02,PAID_MEMBERSHIP_TERMS_V1,,,$", row);
        Assert.DoesNotContain(left.ToString(), data.Csv);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task TermEndedLessThanThirtyDaysAgoIsNotLabelledYet()
    {
        Consent(_sharing, true);
        var company = Guid.NewGuid();
        _history.Flags.Add(Flag(_sharing, company, new DateOnly(2026, 9, 15), 30));
        _outcomes.Terms.Add(Term(_sharing, company, new DateTimeOffset(2026, 10, 15, 0, 0, 0, TimeSpan.Zero), 1));

        var data = await Get();

        Assert.Equal(_sharing, Assert.Single(_outcomes.Asked));
        Assert.Equal(0, data.Rows);
    }
}
