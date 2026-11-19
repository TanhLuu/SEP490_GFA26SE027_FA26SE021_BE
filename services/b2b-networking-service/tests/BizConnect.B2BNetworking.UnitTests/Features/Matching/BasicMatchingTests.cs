using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.SweepRecommendations;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>Partner suggestions while the AI Service is off, slow or answering invalid data.</summary>
public sealed class BasicMatchingTests
{
    private static readonly Guid Tenant = Guid.NewGuid(), Need = Guid.NewGuid(), Owner = Guid.NewGuid();
    private static readonly MatchingCompany Carton = Company("Bao Bì Minh Phát", "Bán thùng carton 5 lớp", "Giao hàng toàn quốc, có VAT");
    private static readonly MatchingCompany Rice = Company("Gạo Sóc Trăng", "Bán gạo ST25", "Giao hàng toàn quốc, có VAT");
    private readonly Store _store = new();
    private readonly FakeAi _ai = new();
    private readonly FixedClock _clock = new();
    private readonly MatchingAvailability _availability = new();

    private static MatchingCompany Company(string name, string title, string description, string? category = null, string? parent = null) =>
        new(Guid.NewGuid(), name, "", 1, [], [new(Guid.NewGuid(), "SELL", title, description, SourceVersion: 3, CategoryCode: category, ParentCategoryCode: parent)]);

    private static MatchingContext Context(params MatchingCompany[] candidates) => Context(null, null, candidates);
    private static MatchingContext Context(string? category, string? parent, params MatchingCompany[] candidates) => new(Tenant,
        new MatchingSubject("BUSINESS_NEED", Need, "Cần mua thùng carton", "Giao hàng toàn quốc", "BUY", 1,
            CategoryCode: category, ParentCategoryCode: parent), 10, candidates, CandidateSetVersion: "product1.hash", OwnerCompanyId: Owner);

    private MatchingActions Actions() => new(null!, _ai, new MatchingLimits(), _store, _clock, NullLogger<MatchingActions>.Instance,
        availability: _availability);

    private Task<RecommendationsView> Run(MatchingContext context, bool interactive = true) =>
        Actions().RunAsync(context, _ => Task.FromResult(context), interactive, default);

    [Fact, UnitCase("FN-036-01", "UTCID22", "N", Pre = "AI Service is off (503); BUY post 'thùng carton'; partners sell carton and rice",
        Input = "View recommended partners", Return = "Carton seller suggested as a basic suggestion; list stored under the basic version")]
    public async Task FN036_01_UTCID22_AiOffGivesBasicSuggestions()
    {
        _ai.Failure = new RequestFailure(503, "AI_MATCHING_NOT_CONFIGURED");

        var view = await Run(Context(Carton, Rice));

        Assert.Equal(BasicMatching.RankingMethod, view.RankingMethod);
        var item = Assert.Single(view.Items);
        Assert.Equal(Carton.CompanyId, item.CompanyId);
        Assert.Equal(BasicMatching.ScoreKind, item.ScoreKind);
        Assert.Equal(Carton.Posts![0].BusinessNeedId, item.RelatedPost!.BusinessNeedId);
        Assert.Equal("basic1.hash", _store.SavedVersion);
    }

    [Fact, UnitCase("FN-036-01", "UTCID23", "A", Pre = "AI Service is off; partners share only delivery/VAT words with the post",
        Input = "BUY 'thùng carton' vs SELL 'gạo ST25', 'phân bón', 'cà phê' with the same delivery text", Return = "No partner suggested")]
    public async Task FN036_01_UTCID23_SharedBoilerplateIsNotAMatch()
    {
        _ai.Failure = new RequestFailure(503, "AI_MATCHING_UNAVAILABLE");

        var view = await Run(Context(Rice, Company("Phân Bón Việt", "Bán phân bón NPK", "Giao hàng toàn quốc, có VAT"),
            Company("Cà Phê Đất Việt", "Bán cà phê rang xay", "Giao hàng toàn quốc, có VAT")));

        Assert.Empty(view.Items);
    }

    [Fact, UnitCase("FN-036-01", "UTCID24", "A", Pre = "AI Service is off; partner sells carton in an unrelated category group",
        Input = "subject category PKG-BOX (parent PKG); partner category FOOD-RICE (parent FOOD)", Return = "Partner excluded")]
    public async Task FN036_01_UTCID24_CategoryConflictIsExcluded()
    {
        _ai.Failure = new RequestFailure(504, "AI_MATCHING_TIMEOUT");

        var view = await Run(Context("PKG-BOX", "PKG", Company("Lạc Đề", "Bán thùng carton", "", "FOOD-RICE", "FOOD")), interactive: false);

        Assert.Empty(view.Items);
    }

    [Fact, UnitCase("FN-036-01", "UTCID25", "N", Pre = "AI Service answers successfully with no fitting partner",
        Input = "AI result with 0 items", Return = "Empty AI list kept; basic ranking not used")]
    public async Task FN036_01_UTCID25_EmptyAiAnswerIsNotFilledIn()
    {
        var view = await Run(Context(Carton));

        Assert.Empty(view.Items);
        Assert.NotEqual(BasicMatching.RankingMethod, view.RankingMethod);
        Assert.Equal("product1.hash", _store.SavedVersion);
    }

    [Fact, UnitCase("FN-036-01", "UTCID26", "A", Pre = "Current AI-verified list stored for the same post version; AI Service is off",
        Input = "Background refresh", Return = "Verified list kept; refresh fails and is retried", Exception = "RequestFailure 503 AI_MATCHING_UNAVAILABLE")]
    public async Task FN036_01_UTCID26_VerifiedListIsNotReplaced()
    {
        _store.Set = new(null, null, TestData.T0, [], 1, "product1.hash");
        _ai.Failure = new RequestFailure(503, "AI_MATCHING_UNAVAILABLE");

        var error = await Assert.ThrowsAsync<RequestFailure>(() => Run(Context(Carton), interactive: false));

        Assert.Equal("AI_MATCHING_UNAVAILABLE", error.Code);
        Assert.Null(_store.SavedVersion);
    }

    [Fact, UnitCase("FN-036-01", "UTCID27", "B", Pre = "AI Service failed once (pause 120 s)",
        Input = "second request at +119 s, third at +120 s", Return = "+119 s answers basic without calling AI; +120 s calls AI again")]
    public async Task FN036_01_UTCID27_FailurePausesAiCalls()
    {
        _ai.Failure = new RequestFailure(503, "AI_MATCHING_UNAVAILABLE");
        await Run(Context(Carton));
        _clock.UtcNow = TestData.T0.AddSeconds(119);

        var paused = await Run(Context(Carton));
        Assert.Equal(1, _ai.Calls);
        Assert.Equal(BasicMatching.RankingMethod, paused.RankingMethod);

        _ai.Failure = null;
        _clock.UtcNow = TestData.T0.AddSeconds(120);
        await Run(Context(Carton));
        Assert.Equal(2, _ai.Calls);
        Assert.False(_availability.Paused(_clock.UtcNow));
    }

    [Fact, UnitCase("FN-036-01", "UTCID28", "A", Pre = "AI Service answers with a score kind it may not use",
        Input = "AI item with score kind BASIC_KEYWORD", Return = "AI answer discarded; basic ranking shown instead")]
    public async Task FN036_01_UTCID28_InvalidAiAnswerFallsBack()
    {
        _ai.Answer = c => new(Tenant, "BUSINESS_NEED", Need,
            [new AiCompanyRecommendation(Rice.CompanyId, 1, 0.9, ScoreKind: BasicMatching.ScoreKind, MatchedPostId: Rice.Posts![0].BusinessNeedId, MatchedPostVersion: 3)]);

        var view = await Run(Context(Carton, Rice));

        Assert.Equal(Carton.CompanyId, Assert.Single(view.Items).CompanyId);
        Assert.Equal(BasicMatching.RankingMethod, view.RankingMethod);
    }

    [Fact, UnitCase("FN-036-01", "UTCID29", "B", Pre = "Basic list stored for the current candidates; upgrade after 15 minutes",
        Input = "list age 14 / 16 minutes", Return = "14: kept; 16: marked for an AI refresh")]
    public async Task FN036_01_UTCID29_BasicListIsUpgradedLater()
    {
        Assert.Equal(0, await SweepBasicListAsync(14));
        Assert.Equal(1, await SweepBasicListAsync(16));
    }

    private async Task<int> SweepBasicListAsync(int minutes)
    {
        var expected = MatchingText.CandidateSetVersion([Carton], new HashSet<Guid>());
        _store.Version = new(new(RecommendationKey.Need, Need, Tenant), false, 1, MatchingText.BasicVersion(expected),
            TestData.T0.AddMinutes(-minutes), new(Owner, "ACTIVE", 1, "BUY", TestData.T0.AddDays(1)));
        _store.Active.Add(Owner);
        return (await new SweepRecommendationsCommandHandler(_store, new MatchingStore(Carton), new(), _clock, new()).Handle(new(), default)).MarkedDirty;
    }

    [Fact, UnitCase("FN-036-01", "UTCID30", "N", Pre = "Basic list stored while AI was off", Input = "Owner opens the post's suggestions",
        Return = "READY list labelled as basic suggestions (not AI-verified)")]
    public async Task FN036_01_UTCID30_StoredBasicListIsShownAsBasic()
    {
        var post = Carton.Posts![0];
        _store.Set = new(null, null, TestData.T0, [new(Carton.CompanyId, 0.8, 1, BasicMatching.ScoreKind, post.BusinessNeedId, post.SourceVersion)],
            1, "basic1.hash");
        var need = new BusinessNeed { BusinessNeedId = Need, CompanyId = Owner, NeedType = NeedType.BUY, Version = 1 };
        var reader = new RecommendationActions(new MatchingStore(Carton), _store, new(), TestActor.Owner(Owner), _clock);

        var view = await reader.NeedViewAsync(need, Tenant, 10, default);

        Assert.Equal("READY", view.Status);
        Assert.Equal(BasicMatching.RankingMethod, view.RankingMethod);
        Assert.Equal(BasicMatching.ScoreKind, Assert.Single(view.Items).ScoreKind);
    }

    [Fact, UnitCase("FN-036-01", "UTCID31", "N", Pre = "Current AI-verified list stored; AI provider switched off by the administrator",
        Input = "Background refresh; AI answers AI_MATCHING_DISABLED", Return = "Basic list replaces the AI list; AI marked off for every association")]
    public async Task FN036_01_UTCID31_SwitchedOffAiReplacesVerifiedList()
    {
        _store.Set = new(null, null, TestData.T0, [], 1, "product1.hash");
        _ai.Failure = new RequestFailure(503, MatchingAvailabilityCodes.Disabled);

        var view = await Run(Context(Carton), interactive: false);

        Assert.Equal(Carton.CompanyId, Assert.Single(view.Items).CompanyId);
        Assert.Equal("basic1.hash", _store.SavedVersion);
        Assert.True(await _availability.OffAsync(Guid.NewGuid(), _clock.UtcNow, default));
    }

    [Fact, UnitCase("FN-036-01", "UTCID32", "B", Pre = "AI known to be off (recheck after 600 s)",
        Input = "background refresh; then owner's refresh after AI is switched back on", Return = "Background: basic without calling AI; owner: AI called, off state cleared")]
    public async Task FN036_01_UTCID32_OwnerRefreshNoticesAiBackOn()
    {
        await _availability.TurnedOffAsync(null, _clock.UtcNow, TimeSpan.FromSeconds(600), default);

        var background = await Run(Context(Carton), interactive: false);
        Assert.Equal(0, _ai.Calls);
        Assert.Equal(BasicMatching.RankingMethod, background.RankingMethod);

        var owner = await Run(Context(Carton));
        Assert.Equal(1, _ai.Calls);
        Assert.NotEqual(BasicMatching.RankingMethod, owner.RankingMethod);
        Assert.False(await _availability.OffAsync(Tenant, _clock.UtcNow, default));
    }

    [Fact, UnitCase("FN-036-01", "UTCID33", "B", Pre = "AI known to be off",
        Input = "sweep over an AI-verified list, and over a basic list 60 minutes old", Return = "AI list marked for refresh; basic list kept until AI is back")]
    public async Task FN036_01_UTCID33_SweepReplacesOnlyAiListsWhileOff()
    {
        await _availability.TurnedOffAsync(null, _clock.UtcNow, TimeSpan.FromSeconds(600), default);
        var expected = MatchingText.CandidateSetVersion([Carton], new HashSet<Guid>());

        Assert.Equal(1, await SweepAsync(expected, 1));
        Assert.Equal(0, await SweepAsync(MatchingText.BasicVersion(expected), 60));
    }

    [Fact, UnitCase("FN-036-01", "UTCID34", "A", Pre = "AI policy of one association is off",
        Input = "AI answers AI_MATCHING_TENANT_DISABLED for association A", Return = "Only association A is marked off")]
    public async Task FN036_01_UTCID34_AssociationOffDoesNotAffectOthers()
    {
        _ai.Failure = new RequestFailure(503, MatchingAvailabilityCodes.TenantDisabled);

        await Run(Context(Carton), interactive: false);

        Assert.True(await _availability.OffAsync(Tenant, _clock.UtcNow, default));
        Assert.False(await _availability.OffAsync(Guid.NewGuid(), _clock.UtcNow, default));
    }

    [Fact, UnitCase("FN-036-01", "UTCID35", "N", Pre = "Stored list of a post", Input = "basic result with one partner (score kind BASIC_KEYWORD)",
        Return = "List completed with the basic item and its matched post")]
    public void FN036_01_UTCID35_BasicItemIsStored()
    {
        var set = NeedRecommendationSetRules.Create(Need, Tenant, TestData.T0);
        var post = Carton.Posts![0];

        set.Complete(1, "basic1.hash", null, [new(Carton.CompanyId, 0.8, 1, BasicMatching.ScoreKind, post.BusinessNeedId, post.SourceVersion)], TestData.T0);

        var item = Assert.Single(set.Items);
        Assert.Equal(BasicMatching.ScoreKind, item.ScoreKind);
        Assert.Equal(post.BusinessNeedId, item.MatchedPostId);
        Assert.Equal("basic1.hash", set.CandidateSetVersion);
    }

    private async Task<int> SweepAsync(string? version, int minutes)
    {
        _store.Version = new(new(RecommendationKey.Need, Need, Tenant), false, 1, version,
            TestData.T0.AddMinutes(-minutes), new(Owner, "ACTIVE", 1, "BUY", TestData.T0.AddDays(1)));
        _store.Active.Add(Owner);
        return (await new SweepRecommendationsCommandHandler(_store, new MatchingStore(Carton), new(), _clock, new(), _availability)
            .Handle(new(), default)).MarkedDirty;
    }

    private sealed class FakeAi : IB2BMatchingAiClient
    {
        public RequestFailure? Failure;
        public Func<MatchingContext, AiMatchingResult>? Answer;
        public int Calls;
        public Task<AiMatchingResult> RecommendCompaniesForNeedAsync(MatchingContext context, CancellationToken ct)
        {
            Calls++;
            if (Failure is not null) throw Failure;
            return Task.FromResult(Answer?.Invoke(context) ?? new AiMatchingResult(Tenant, "BUSINESS_NEED", Need, []));
        }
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
        public StoredRecommendationSet? Set;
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
}
