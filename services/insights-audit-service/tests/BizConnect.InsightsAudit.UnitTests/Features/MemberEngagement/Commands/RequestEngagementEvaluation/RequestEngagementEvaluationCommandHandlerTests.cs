using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RequestEngagementEvaluation;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.UnitTests.Common;
using MediatR;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Commands.RequestEngagementEvaluation;

public sealed class RequestEngagementEvaluationCommandHandlerTests
{
    private sealed class Evaluations : ISender
    {
        public List<object> Sent { get; } = [];
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
        {
            Sent.Add(request);
            return Task.FromResult((TResponse)(object)new EngagementEvaluationResult(TestData.Tenant, TestData.T0, 1, 0, 0, 0, 0, null));
        }
        public Task Send<TRequest>(TRequest request, CancellationToken ct = default) where TRequest : IRequest => throw new NotSupportedException();
        public Task<object?> Send(object request, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class Settings(DateTimeOffset? changedAt) : IEngagementTenantSettingsStore
    {
        public Task<EngagementTenantSettings?> FindAsync(Guid tenant, CancellationToken ct) => Task.FromResult(changedAt is null ? null
            : new EngagementTenantSettings { TenantId = tenant, UpdatedAt = changedAt.Value });
        public Task SaveAsync(EngagementTenantSettings settings, bool isNew, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<Guid>> SharingTenantsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([]);
    }

    private readonly FakeFlagStore _flags = new();
    private readonly Evaluations _evaluations = new();

    private void EvaluatedAgo(TimeSpan ago) =>
        _flags.Evaluations.Add(new EngagementEvaluation { EvaluationId = Guid.NewGuid(), TenantId = TestData.Tenant, EvaluatedAt = TestData.T0 - ago });

    private Task<EngagementEvaluationResult> Request(TestActor? actor = null, DateTimeOffset? settingsChangedAt = null) =>
        new RequestEngagementEvaluationCommandHandler(actor ?? new TestActor(), _flags, _evaluations, new FixedClock(TestData.T0), new Settings(settingsChangedAt))
            .Handle(new(TestData.Tenant), default);

    [Fact]
    public async Task FirstRequestRunsEvaluation()
    {
        await Request();

        Assert.Equal(TestData.Tenant, Assert.IsType<EvaluateEngagementFlagsCommand>(Assert.Single(_evaluations.Sent)).TenantId);
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public async Task RerunWaitsTenMinutes(int minutesAgo, bool runs)
    {
        EvaluatedAgo(TimeSpan.FromMinutes(minutesAgo));

        if (runs) await Request();
        else await Expect.Failure(() => Request(), 429, "ENGAGEMENT_EVALUATION_TOO_SOON");
        Assert.Equal(runs ? 1 : 0, _evaluations.Sent.Count);
    }

    [Fact]
    public async Task ChangedSettingsAllowRerunAtOnce()
    {
        EvaluatedAgo(TimeSpan.FromMinutes(2));

        await Request(settingsChangedAt: TestData.T0.AddMinutes(-1));

        Assert.Single(_evaluations.Sent);
    }

    [Fact]
    public Task SuperAdminCannotRequest() =>
        Expect.Failure(() => Request(TestActor.SuperAdmin().With("INSIGHTS_REPORT_READ")), 403, "FORBIDDEN");
}
