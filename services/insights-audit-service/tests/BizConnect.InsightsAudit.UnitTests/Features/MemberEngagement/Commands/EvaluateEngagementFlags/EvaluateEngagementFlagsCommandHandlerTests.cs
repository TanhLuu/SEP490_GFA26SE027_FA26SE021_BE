using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using MediatR;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.EvaluateEngagementFlags;

public sealed class EvaluateEngagementFlagsCommandHandlerTests
{
    private readonly FakePackagePolicy policy = new();
    private readonly FakeFacts facts = new();
    private readonly FakeClassifier classifier = new();
    private readonly FakeFlagStore store = new();
    private readonly FakeAlerts alerts = new();
    private readonly FixedClock clock = new(TestData.T0);

    private EvaluateEngagementFlagsCommandHandler Handler() =>
        new(policy, new FakeRoster(facts.Members.Keys.Select(id => new EngagementMember(TestData.Tenant, id, Guid.NewGuid())).ToArray()),
            facts, classifier, store, alerts, clock);
    private Task<EngagementEvaluationResult> Run() => Handler().Handle(new(TestData.Tenant), default);
    private Guid Quiet() => facts.Add([0, 0, 0, 0], [3, 2, 1, 0], TestData.T0.AddDays(10));
    private Guid Active() => facts.Add([2, 1, 1, 1], [1, 1, 0, 0], TestData.T0.AddDays(200));

    private sealed class MissingModel : IEngagementClassifier
    {
        public Task<ClassificationBatch> ClassifyAsync(Guid tenant, IReadOnlyList<MemberSignals> members, double? threshold, AssociationAverages? association, CancellationToken ct) =>
            throw new BizConnect.InsightsAudit.Domain.Rules.InsightsFailure(BizConnect.InsightsAudit.Domain.Rules.InsightsFailureKind.Unavailable, "AI_MODEL_NOT_READY");
    }

    private RequestEngagementEvaluationCommandHandler Rerun(TestActor actor) => new(actor, store, new DirectSender(Handler()), clock);

    private sealed class DirectSender(EvaluateEngagementFlagsCommandHandler handler) : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default) =>
            request is EvaluateEngagementFlagsCommand command ? (Task<TResponse>)(object)handler.Handle(command, ct) : throw new NotSupportedException();
        public Task Send<TRequest>(TRequest request, CancellationToken ct = default) where TRequest : IRequest => throw new NotSupportedException();
        public Task<object?> Send(object request, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private readonly FakeSettingsStore settings = new();

    private Task<EngagementTenantSettingsView> Update(TestActor actor, bool share, double? threshold, int version = 0) =>
        new UpdateEngagementSettingsCommandHandler(actor, settings, clock).Handle(new(TestData.Tenant, new(share, threshold, version)), default);
    private static MemberEngagementFlag Flag(Guid tenant, Guid company, DateOnly day, DateOnly termEnd, bool renewed = false, int events = 0) => new()
    {
        FlagId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, MembershipId = company, PeriodDate = day, EvaluatedAt = TestData.T0,
        Classification = EngagementClassification.NORMAL,
        FeaturesJson = EngagementFlagJson.Write(new FlagFeatures(MemberAssessmentContract.Codes.Select((c, i) => new FlagActivity(c, i == 0 ? events : 0, 1)).ToArray(),
            4, termEnd.DayNumber - day.DayNumber, renewed))
    };

    private sealed class FakeSettingsStore : IEngagementTenantSettingsStore
    {
        private readonly Dictionary<Guid, EngagementTenantSettings> rows = new();
        public Task<EngagementTenantSettings?> FindAsync(Guid tenant, CancellationToken ct) => Task.FromResult(rows.GetValueOrDefault(tenant));
        public Task SaveAsync(EngagementTenantSettings settings, bool isNew, CancellationToken ct) { rows[settings.TenantId] = settings; return Task.CompletedTask; }
        public Task<IReadOnlyList<Guid>> SharingTenantsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Guid>>(rows.Values.Where(r => r.ShareForTraining).Select(r => r.TenantId).ToArray());
    }

    [Fact]
    public async Task UnavailableMemberIsSkipped()
    {
        Active(); facts.Unavailable.Add(Quiet());

        var result = await Run();

        Assert.Equal((1, 1), (result.Skipped, store.Flags.Count));
    }

    [Fact]
    public async Task ClassifierDownSavesNothing()
    {
        Quiet(); classifier.Down = true;

        await Expect.Failure(Run, 503, "AI_CLASSIFIER_UNAVAILABLE");
        Assert.Empty(store.Evaluations);
    }

    [Fact]
    public async Task MissingQualifiedModelStillCollectsFactsWithoutClaimingAPrediction()
    {
        var company = Quiet();
        var handler = new EvaluateEngagementFlagsCommandHandler(policy,
            new FakeRoster([new EngagementMember(TestData.Tenant, company, Guid.NewGuid())]),
            facts, new MissingModel(), store, alerts, clock);
        var result = await handler.Handle(new(TestData.Tenant), default);
        Assert.Equal((1, 0, 1, 0), (result.Members, result.NeedsAttention, result.InsufficientData, result.Skipped));
        var flag = Assert.Single(store.Flags);
        Assert.Null(flag.Probability);
        Assert.Equal(6, EngagementFlagJson.Features(flag.FeaturesJson)!.PreviousTotal);
        Assert.Contains(EngagementFlagJson.Reasons(flag.ReasonsJson), r => r.Code == "MODEL_NOT_READY");
        Assert.Empty(alerts.Sent);
    }

    [Fact]
    public async Task PackageWithoutAnalyticsIsRefused()
    {
        Quiet(); policy.Disabled = "ADVANCED_ANALYTICS";

        await Expect.Failure(Run, 403, "PACKAGE_CAPABILITY_DISABLED");
        Assert.Equal(0, classifier.Calls);
    }

    [Fact]
    public async Task RerunTooSoonIsRefused()
    {
        Quiet();
        await Run();
        clock.Now = TestData.T0.AddMinutes(9);

        await Expect.Failure(() => Rerun(new TestActor()).Handle(new(TestData.Tenant), default), 429, "ENGAGEMENT_EVALUATION_TOO_SOON");
    }
}
