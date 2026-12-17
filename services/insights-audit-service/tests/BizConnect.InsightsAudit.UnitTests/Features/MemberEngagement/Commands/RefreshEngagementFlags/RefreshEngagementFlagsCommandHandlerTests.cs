using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshEngagementFlags;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.UnitTests.Common;
using MediatR;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.RefreshEngagementFlags;

public sealed class RefreshEngagementFlagsCommandHandlerTests
{
    private sealed class Evaluations(Exception? failure = null) : ISender
    {
        public List<object> Sent { get; } = [];
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
        {
            Sent.Add(request);
            if (failure is not null) throw failure;
            return Task.FromResult((TResponse)(object)new EngagementEvaluationResult(TestData.Tenant, TestData.T0, 6, 2, 0, 0, 0, null));
        }
        public Task Send<TRequest>(TRequest request, CancellationToken ct = default) where TRequest : IRequest => throw new NotSupportedException();
        public Task<object?> Send(object request, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private readonly FakeFlagStore _flags = new();
    private readonly EngagementRefreshGate _gate = new();

    private void EvaluatedAgo(TimeSpan ago) =>
        _flags.Evaluations.Add(new EngagementEvaluation { EvaluationId = Guid.NewGuid(), TenantId = TestData.Tenant, EvaluatedAt = TestData.T0 - ago });

    private Task<EngagementRefreshResult> Refresh(Evaluations evaluations, TestActor? actor = null) =>
        new RefreshEngagementFlagsCommandHandler(actor ?? new TestActor(), _flags, evaluations, new FixedClock(TestData.T0), _gate)
            .Handle(new(TestData.Tenant), default);

    [Fact]
    public async Task RefreshClassifiesEveryMemberAndReportsTheCounts()
    {
        var evaluations = new Evaluations();

        var result = await Refresh(evaluations);

        Assert.True(result.Refreshed);
        Assert.Equal(TestData.T0, result.EvaluatedAt);
        Assert.Equal(6, result.Evaluation!.Members);
        Assert.Equal(TestData.Tenant, Assert.IsType<EvaluateEngagementFlagsCommand>(Assert.Single(evaluations.Sent)).TenantId);
    }

    [Fact]
    public async Task DataRefreshedWithinThirtySecondsIsKept()
    {
        EvaluatedAgo(TimeSpan.FromSeconds(10));
        var evaluations = new Evaluations();

        var result = await Refresh(evaluations);

        Assert.False(result.Refreshed);
        Assert.Equal(TestData.T0 - TimeSpan.FromSeconds(10), result.EvaluatedAt);
        Assert.Empty(evaluations.Sent);
    }

    [Fact]
    public async Task RefreshesWithinTheTenMinutesThatBlockReevaluation()
    {
        EvaluatedAgo(EngagementFlagRules.DataRefreshInterval);
        var evaluations = new Evaluations();

        var result = await Refresh(evaluations);

        Assert.True(result.Refreshed);
        Assert.Single(evaluations.Sent);
    }

    [Fact]
    public async Task ARefreshAlreadyRunningForTheAssociationIsNotStartedTwice()
    {
        Assert.True(_gate.TryStart(TestData.Tenant));
        var evaluations = new Evaluations();

        var result = await Refresh(evaluations);

        Assert.False(result.Refreshed);
        Assert.Empty(evaluations.Sent);
    }

    [Fact]
    public async Task UnavailableSourceIsReportedAndReleasesTheAssociation()
    {
        var evaluations = new Evaluations(new InsightsFailure(InsightsFailureKind.Unavailable, "SOURCE_UNAVAILABLE"));

        await Expect.Failure(() => Refresh(evaluations), 503, "SOURCE_UNAVAILABLE");

        Assert.True(_gate.TryStart(TestData.Tenant));
    }

    [Fact]
    public async Task DisabledPackageIsReported()
    {
        var evaluations = new Evaluations(new InsightsFailure(InsightsFailureKind.Forbidden, "PACKAGE_CAPABILITY_DISABLED"));

        await Expect.Failure(() => Refresh(evaluations), 403, "PACKAGE_CAPABILITY_DISABLED");
    }

    [Fact]
    public async Task OtherAssociationIsRefused()
    {
        var evaluations = new Evaluations();

        await Assert.ThrowsAsync<InsightsFailure>(() => Refresh(evaluations, new TestActor { TenantId = Guid.NewGuid() }));

        Assert.Empty(evaluations.Sent);
    }
}
