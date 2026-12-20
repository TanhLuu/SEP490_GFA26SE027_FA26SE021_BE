using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.SweepRecommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Commands.SweepRecommendations;
/// <summary>Partner suggestions while the AI Service is off, slow or answering invalid data.</summary>
public sealed class SweepRecommendationsCommandHandlerTests
{
    private static readonly Guid Tenant = Guid.NewGuid(), Need = Guid.NewGuid(), Owner = Guid.NewGuid();
    private static readonly MatchingCompany Carton = Company("Bao Bì Minh Phát", "Bán thùng carton 5 lớp", "Giao hàng toàn quốc, có VAT");
    private readonly Store _store = new();
    private readonly FixedClock _clock = new();
    private readonly MatchingAvailability _availability = new();

    private static MatchingCompany Company(string name, string title, string description, string? category = null, string? parent = null) =>
        new(Guid.NewGuid(), name, "", 1, [], [new(Guid.NewGuid(), "SELL", title, description, SourceVersion: 3, CategoryCode: category, ParentCategoryCode: parent)]);

    private async Task<int> SweepBasicListAsync(int minutes)
    {
        var expected = MatchingText.CandidateSetVersion([Carton], new HashSet<Guid>());
        _store.Version = new(new(RecommendationKey.Need, Need, Tenant), false, 1, MatchingText.BasicVersion(expected),
            TestData.T0.AddMinutes(-minutes), new(Owner, "ACTIVE", 1, "BUY", TestData.T0.AddDays(1)));
        _store.Active.Add(Owner);
        return (await new SweepRecommendationsCommandHandler(_store, new MatchingStore(Carton), new(), _clock, new()).Handle(new(), default)).MarkedDirty;
    }

    private async Task<int> SweepAsync(string? version, int minutes)
    {
        _store.Version = new(new(RecommendationKey.Need, Need, Tenant), false, 1, version,
            TestData.T0.AddMinutes(-minutes), new(Owner, "ACTIVE", 1, "BUY", TestData.T0.AddDays(1)));
        _store.Active.Add(Owner);
        return (await new SweepRecommendationsCommandHandler(_store, new MatchingStore(Carton), new(), _clock, new(), _availability)
            .Handle(new(), default)).MarkedDirty;
    }

    [Theory]
    [InlineData(-1, 1)] // the delivery window ended an hour ago: the list is refreshed away
    [InlineData(24, 0)] // still open: a fresh, current list stays
    public async Task APostWhoseDeliveryWindowEndedLosesItsList(int hours, int dirty)
    {
        var expected = MatchingText.BasicVersion(MatchingText.CandidateSetVersion([Carton], new HashSet<Guid>()));
        _store.Version = new(new(RecommendationKey.Need, Need, Tenant), false, 1, expected, TestData.T0.AddMinutes(-1),
            new(Owner, "ACTIVE", 1, "BUY", TestData.T0.AddDays(1), TestData.T0.AddHours(hours)));
        _store.Active.Add(Owner);

        var result = await new SweepRecommendationsCommandHandler(_store, new MatchingStore(Carton), new(), _clock, new()).Handle(new(), default);

        Assert.Equal(dirty, result.MarkedDirty);
    }

    [Fact]
    public void MatchingRefusesAPostWhoseDeliveryWindowEnded()
    {
        var need = new BusinessNeed { Status = BusinessNeedStatus.ACTIVE, ExpiresAt = TestData.T0.AddDays(1), RequiredUntil = TestData.T0.AddHours(-1) };

        var error = Assert.Throws<RequestFailure>(() => MatchingPolicy.Need(need, Tenant, true, TestData.T0));
        Assert.Equal("MATCHING_NEED_NOT_EFFECTIVE", error.Code);
    }

    private sealed class MatchingStore(params MatchingCompany[] companies) : IMatchingContextStore
    {
        public Task<BusinessNeed?> NeedAsync(Guid company, Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<BusinessNeed?> NeedByIdAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct) => Task.FromResult(true);
        public Task<IReadOnlyList<MatchingCompany>> TenantCandidatesAsync(Guid tenant, MatchingLimits limits, IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MatchingCompany>>(companies);
        public Task<IReadOnlySet<Guid>> ExcludedForNeedAsync(Guid owner, Guid need, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());
        public Task<IReadOnlyDictionary<Guid, MatchingUnit>> UnitsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, MatchingUnit>>(new Dictionary<Guid, MatchingUnit>());
    }

    private sealed class Store : IRecommendationStore
    {
        public StoredRecommendationSet? Set { get; set; }
        public RecommendationSetVersions? Version;
        public string? SavedVersion;
        public HashSet<Guid> Active = [];
        public Task<StoredRecommendationSet?> NeedSetAsync(Guid need, Guid tenant, CancellationToken ct) => Task.FromResult(Set);
        public Task<bool> SaveAsync(RecommendationKey key, long subjectVersion, string candidateSetVersion, Guid? runId, IReadOnlyList<RecommendedCompany> items, DateTimeOffset now, CancellationToken ct)
        {
            SavedVersion = candidateSetVersion;
            return Task.FromResult(true);
        }
        public Task<int> RecordRecommendedAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct) => Task.FromResult(0);
        public Task<IReadOnlyList<RecommendationSetVersions>> VersionsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RecommendationSetVersions>>(Version is null ? [] : [Version]);
        public Task<IReadOnlySet<Guid>> ActiveMembersAsync(Guid tenant, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(Active);
        public Task<IReadOnlyList<RecommendationSubjectCandidate>> MissingSetsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RecommendationSubjectCandidate>>([]);
        public Task<int> CreateAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct) => Task.FromResult(0);
        public Task<int> MarkDirtyAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct) => Task.FromResult(keys.Count);
        public Task<IReadOnlyDictionary<Guid, RecommendationFeedbackState>> FeedbackAsync(Guid need, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, RecommendationFeedbackState>>(new Dictionary<Guid, RecommendationFeedbackState>());
        public Task DeleteAsync(RecommendationKey key, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<RecommendationKey>> DueAsync(DateTimeOffset now, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> ClaimAsync(RecommendationKey key, DateTimeOffset now, TimeSpan lease, CancellationToken ct) => throw new NotSupportedException();
        public Task FailAsync(RecommendationKey key, string code, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> MarkNeedDirtyAsync(Guid need, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task SetDismissedAsync(Guid need, Guid company, bool dismissed, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> MarkSeenAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<PagedResult<BusinessNeed>> OwnScopedNeedsAsync(Guid company, Guid tenant, Pagination page, CancellationToken ct) => throw new NotSupportedException();
    }

    private readonly World _world = new();
    private readonly Recommendations _recommendations = new();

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

    [Fact]
    public async Task BasicListIsUpgradedLater()
    {
        Assert.Equal(0, await SweepBasicListAsync(14));
        Assert.Equal(1, await SweepBasicListAsync(16));
    }

    [Fact]
    public async Task SweepReplacesOnlyAiListsWhileOff()
    {
        await _availability.TurnedOffAsync(null, _clock.UtcNow, TimeSpan.FromSeconds(600), default);
        var expected = MatchingText.CandidateSetVersion([Carton], new HashSet<Guid>());

        Assert.Equal(1, await SweepAsync(expected, 1));
        Assert.Equal(0, await SweepAsync(MatchingText.BasicVersion(expected), 60));
    }

    [Fact]
    public async Task SweepMarksStaleEvidenceEvenWhenSubjectAndCandidateHashAreUnchanged()
    {
        _recommendations.Set = new(null, null, TestData.T0, [new(_world.Partner.CompanyId, 0.8, 1,
            MatchedPostId: _world.PostId, MatchedPostVersion: 1)], _world.Need.Version);
        _recommendations.Version = new(new(RecommendationKey.Need, _world.Need.BusinessNeedId, _world.Tenant), false,
            _world.Need.Version, MatchingText.CandidateSetVersion([_world.Partner], []), TestData.T0,
            new(_world.Need.CompanyId, "ACTIVE", _world.Need.Version, "BUY", _world.Need.ExpiresAt));
        _recommendations.Active.Add(_world.Need.CompanyId);

        var result = await new SweepRecommendationsCommandHandler(_recommendations, _world, new(), new FixedClock(), new()).Handle(new(), default);

        Assert.Equal(1, result.MarkedDirty);
        Assert.Equal(_world.Need.BusinessNeedId, Assert.Single(_recommendations.Marked).SubjectId);
    }
}
