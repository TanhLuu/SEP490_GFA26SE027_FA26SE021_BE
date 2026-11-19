using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.SweepRecommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendations;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

public sealed class RecommendationRefreshTests
{
    private readonly World _world = new();
    private readonly Recommendations _store = new();

    [Fact]
    public async Task Reading_stale_recommendations_hides_old_evidence_without_marking_or_saving()
    {
        _store.Set = new(null, null, TestData.T0, [new(_world.Partner.CompanyId, 0.8, 1,
            MatchedPostId: _world.PostId, MatchedPostVersion: 1)], _world.Need.Version, MatchingText.RecommendationVersionPrefix + "current");
        var actor = TestActor.Owner(_world.Need.CompanyId);
        var limits = new MatchingLimits();
        var reader = new RecommendationActions(_world, _store, limits, actor, new FixedClock());
        var handler = new GetNeedRecommendationsQueryHandler(new(_world, actor, limits, new FixedClock()), limits, reader);

        var view = await handler.Handle(new(_world.Need.CompanyId, _world.Need.BusinessNeedId, _world.Tenant), default);

        Assert.Empty(view.Items);
        Assert.Equal("PENDING", view.Status);
        Assert.Empty(_store.Marked);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("legacy-cosine-version")]
    public async Task Reading_unverified_algorithm_hides_even_current_post_evidence(string? version)
    {
        _store.Set = new(null, null, TestData.T0, [new(_world.Partner.CompanyId, 0.99, 1,
            MatchedPostId: _world.PostId, MatchedPostVersion: 2)], _world.Need.Version, version);
        var reader = new RecommendationActions(_world, _store, new(), TestActor.Owner(_world.Need.CompanyId), new FixedClock());

        var view = await reader.NeedViewAsync(_world.Need, _world.Tenant, 10, default);

        Assert.Equal("PENDING", view.Status);
        Assert.True(view.Refreshing);
        Assert.Empty(view.Items);
        Assert.Empty(_store.Marked);
    }

    [Fact]
    public async Task Verified_run_with_no_fitting_products_is_ready_and_empty()
    {
        _store.Set = new(null, null, TestData.T0, [], _world.Need.Version, MatchingText.RecommendationVersionPrefix + "current");
        var reader = new RecommendationActions(_world, _store, new(), TestActor.Owner(_world.Need.CompanyId), new FixedClock());

        var view = await reader.NeedViewAsync(_world.Need, _world.Tenant, 10, default);

        Assert.Equal("READY", view.Status);
        Assert.Empty(view.Items);
    }

    [Fact]
    public async Task Sweep_marks_stale_evidence_even_when_subject_and_candidate_hash_are_unchanged()
    {
        _store.Set = new(null, null, TestData.T0, [new(_world.Partner.CompanyId, 0.8, 1,
            MatchedPostId: _world.PostId, MatchedPostVersion: 1)], _world.Need.Version);
        _store.Version = new(new(RecommendationKey.Need, _world.Need.BusinessNeedId, _world.Tenant), false,
            _world.Need.Version, MatchingText.CandidateSetVersion([_world.Partner], []), TestData.T0,
            new(_world.Need.CompanyId, "ACTIVE", _world.Need.Version, "BUY", _world.Need.ExpiresAt));
        _store.Active.Add(_world.Need.CompanyId);

        var result = await new SweepRecommendationsCommandHandler(_store, _world, new(), new FixedClock(), new()).Handle(new(), default);

        Assert.Equal(1, result.MarkedDirty);
        Assert.Equal(_world.Need.BusinessNeedId, Assert.Single(_store.Marked).SubjectId);
    }

    private sealed class World : IMatchingContextStore
    {
        public Guid Tenant = Guid.NewGuid(), PostId = Guid.NewGuid();
        public BusinessNeed Need = new() { BusinessNeedId = Guid.NewGuid(), CompanyId = Guid.NewGuid(),
            Status = BusinessNeedStatus.ACTIVE, NeedType = NeedType.BUY, Version = 1, ExpiresAt = TestData.T0.AddDays(1) };
        public MatchingCompany Partner;
        public World()
        {
            Need.Scopes.Add(new() { TenantId = Tenant });
            Partner = new(Guid.NewGuid(), "Partner", "", 1, [], [new(PostId, "SELL", "Supply", "", SourceVersion: 2)]);
        }
        public Task<BusinessNeed?> NeedAsync(Guid company, Guid id, CancellationToken ct) => Task.FromResult<BusinessNeed?>(Need);
        public Task<BusinessNeed?> NeedByIdAsync(Guid id, CancellationToken ct) => Task.FromResult<BusinessNeed?>(Need);
        public Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct) => Task.FromResult(true);
        public Task<IReadOnlyList<MatchingCompany>> TenantCandidatesAsync(Guid tenant, MatchingLimits limits, IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct) => Task.FromResult<IReadOnlyList<MatchingCompany>>([Partner]);
        public Task<IReadOnlySet<Guid>> ExcludedForNeedAsync(Guid owner, Guid need, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());
        public Task<IReadOnlyDictionary<Guid, MatchingUnit>> UnitsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, MatchingUnit>>(new Dictionary<Guid, MatchingUnit>());
    }
    private sealed class Recommendations : IRecommendationStore
    {
        public StoredRecommendationSet? Set;
        public RecommendationSetVersions? Version;
        public HashSet<Guid> Active = [];
        public List<RecommendationKey> Marked = [];
        public Task<StoredRecommendationSet?> NeedSetAsync(Guid need, Guid tenant, CancellationToken ct) => Task.FromResult(Set);
        public Task<IReadOnlyList<RecommendationSetVersions>> VersionsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RecommendationSetVersions>>(Version is null ? [] : [Version]);
        public Task<IReadOnlySet<Guid>> ActiveMembersAsync(Guid tenant, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(Active);
        public Task<IReadOnlyList<RecommendationSubjectCandidate>> MissingSetsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RecommendationSubjectCandidate>>([]);
        public Task<int> CreateAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct) => Task.FromResult(0);
        public Task<int> MarkDirtyAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct) { Marked.AddRange(keys); return Task.FromResult(keys.Count); }
        public Task<IReadOnlyDictionary<Guid, RecommendationFeedbackState>> FeedbackAsync(Guid need, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, RecommendationFeedbackState>>(new Dictionary<Guid, RecommendationFeedbackState>());
        public Task<bool> SaveAsync(RecommendationKey key, long subjectVersion, string candidateSetVersion, Guid? runId, IReadOnlyList<RecommendedCompany> items, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteAsync(RecommendationKey key, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<RecommendationKey>> DueAsync(DateTimeOffset now, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> ClaimAsync(RecommendationKey key, DateTimeOffset now, TimeSpan lease, CancellationToken ct) => throw new NotSupportedException();
        public Task FailAsync(RecommendationKey key, string code, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> MarkNeedDirtyAsync(Guid need, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> RecordRecommendedAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task SetDismissedAsync(Guid need, Guid company, bool dismissed, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> MarkSeenAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<PagedResult<BusinessNeed>> OwnScopedNeedsAsync(Guid company, Guid tenant, Pagination page, CancellationToken ct) => throw new NotSupportedException();
    }
}
