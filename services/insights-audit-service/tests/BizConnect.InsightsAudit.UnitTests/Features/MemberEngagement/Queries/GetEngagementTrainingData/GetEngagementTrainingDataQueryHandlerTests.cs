using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSettings;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementTrainingData;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Features.MemberEngagement.Queries.GetEngagementTrainingData;

public sealed class GetEngagementTrainingDataQueryHandlerTests
{
    private readonly FakeSettingsStore store = new();
    private readonly FixedClock clock = new(TestData.T0);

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

    [Fact]
    public Task TrainingDataIsSuperAdminOnly() =>
        Expect.Failure(() => new GetEngagementTrainingDataQueryHandler(new TestActor(), store, new NoHistory(), clock, new NoOutcomes()).Handle(new(), default), 403, "FORBIDDEN");
}
