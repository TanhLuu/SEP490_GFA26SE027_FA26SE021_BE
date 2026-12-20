using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace BizConnect.B2BNetworking.UnitTests.Common;

/// <summary>An active BUY post of the owner in association T1, one partner selling, and a recording recommendation store.</summary>
public sealed class RecommendationWorld : IMatchingContextStore
{
    public readonly Guid Tenant = Guid.NewGuid();
    public readonly Guid Owner = Guid.NewGuid();
    public readonly BusinessNeed Need;
    public readonly MatchingCompany Partner = new(Guid.NewGuid(), "Bao Bì Minh Phát", "", 1, [],
        [new(Guid.NewGuid(), "SELL", "Bán thùng carton 5 lớp", "Giao hàng toàn quốc", SourceVersion: 2)]);
    public readonly RecommendationStore Store = new();
    public readonly MatchingAi Ai = new();
    public readonly FixedClock Clock = new();
    public readonly MatchingLimits Limits = new();
    public readonly List<MatchingCompany> ExtraCandidates = [];
    public readonly HashSet<Guid> Excluded = [];
    public readonly HashSet<Guid> IneligibleCandidates = [];
    public bool Eligible { get; set; } = true;
    public RequestFailure? NeedByIdFailure { get; set; }
    public Exception? NeedByIdException { get; set; }
    public TestActor Actor { get; set; }

    public RecommendationWorld()
    {
        Need = new() { BusinessNeedId = Guid.NewGuid(), CompanyId = Owner, Title = "Cần mua thùng carton", Description = "Giao tại Hà Nội",
            Status = BusinessNeedStatus.ACTIVE, NeedType = NeedType.BUY, Version = 1, ExpiresAt = TestData.T0.AddDays(10) };
        Need.Scopes.Add(new() { TenantId = Tenant });
        Actor = TestActor.Owner(Owner);
    }

    public MatchingContextBuilder Builder() => new(this, Actor, Limits, Clock);
    public RecommendationActions Recommendations() => new(this, Store, Limits, Actor, Clock);
    public MatchingActions Matching() => new(Builder(), Ai, Limits, Store, Clock, NullLogger<MatchingActions>.Instance);

    public Task<BusinessNeed?> NeedAsync(Guid company, Guid id, CancellationToken ct) =>
        Task.FromResult(company == Need.CompanyId && id == Need.BusinessNeedId ? Need : null);
    public Task<BusinessNeed?> NeedByIdAsync(Guid id, CancellationToken ct)
    {
        if (NeedByIdException is not null) throw NeedByIdException;
        if (NeedByIdFailure is not null) throw NeedByIdFailure;
        return Task.FromResult(id == Need.BusinessNeedId ? Need : null);
    }
    public Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct) => Task.FromResult(Eligible);
    public Task<IReadOnlyList<MatchingCompany>> TenantCandidatesAsync(Guid tenant, MatchingLimits limits, IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct)
    {
        var all = new[] { Partner }.Concat(ExtraCandidates);
        var selected = restrictTo is null ? all : all.Where(x => restrictTo.Contains(x.CompanyId));
        return Task.FromResult<IReadOnlyList<MatchingCompany>>(selected.Where(x => !IneligibleCandidates.Contains(x.CompanyId)).ToList());
    }
    public Task<IReadOnlySet<Guid>> ExcludedForNeedAsync(Guid owner, Guid need, CancellationToken ct) =>
        Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>(Excluded));
    public Task<IReadOnlyDictionary<Guid, MatchingUnit>> UnitsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, MatchingUnit>>(new Dictionary<Guid, MatchingUnit>());
}

/// <summary>Deterministic AI Service double: returns a configured result, an empty result, or fails.</summary>
public sealed class MatchingAi : IB2BMatchingAiClient
{
    public RequestFailure? Failure { get; set; }
    public Action? OnRecommend { get; set; }
    public AiMatchingResult? Result { get; set; }
    public MatchingContext? LastContext { get; private set; }
    public int Calls { get; private set; }
    public int ExplanationCalls { get; private set; }
    public Guid? ExplainedPostId { get; private set; }
    public long? ExplainedPostVersion { get; private set; }
    public Guid? ExplainRequestId { get; private set; }
    public RequestFailure? ExplainFailure { get; set; }
    public RecommendationExplanationView Explanation { get; set; } = new("Bài đối ứng đã được kiểm tra.", false);

    public Task<AiMatchingResult> RecommendCompaniesForNeedAsync(MatchingContext context, CancellationToken ct)
    {
        Calls++;
        LastContext = context;
        OnRecommend?.Invoke();
        if (Failure is not null) throw Failure;
        return Task.FromResult(Result ?? new AiMatchingResult(context.TenantId, context.Subject.SubjectType, context.Subject.SubjectId, []));
    }
    public Task<RecommendationExplanationView> ExplainAsync(MatchingContext context, Guid company, Guid matchedPostId, long matchedPostVersion, Guid clientRequestId, CancellationToken ct)
    {
        ExplanationCalls++;
        if (ExplainFailure is not null) throw ExplainFailure;
        ExplainedPostId = matchedPostId;
        ExplainedPostVersion = matchedPostVersion;
        ExplainRequestId = clientRequestId;
        return Task.FromResult(Explanation);
    }
}

/// <summary>Stored recommendation lists; records what was claimed, failed, deleted, dismissed and seen.</summary>
public sealed class RecommendationStore : IRecommendationStore
{
    public StoredRecommendationSet? Set { get; set; }
    public bool Claimable { get; set; } = true;
    public List<BusinessNeed> OwnNeeds { get; } = [];
    public List<(RecommendationKey Key, string Code)> Failures { get; } = [];
    public List<RecommendationKey> Deleted { get; } = [];
    public List<RecommendationKey> Saved { get; } = [];
    public List<int> SavedItemCounts { get; } = [];
    public List<(RecommendationKey Key, string CandidateSetVersion)> SavedDetails { get; } = [];
    public List<(RecommendationKey Key, TimeSpan Lease)> Claims { get; } = [];
    public List<RecommendationSetVersions> Versions { get; } = [];
    public List<RecommendationSubjectCandidate> Missing { get; } = [];
    public HashSet<Guid> ActiveMembers { get; } = [];
    public List<RecommendationKey> Created { get; } = [];
    public List<RecommendationKey> MarkedDirty { get; } = [];
    public int NeedSetReads { get; private set; }
    public List<(Guid Need, Guid Company, bool Dismissed)> Dismissals { get; } = [];
    public List<IReadOnlyCollection<Guid>> Seen { get; } = [];
    public Dictionary<Guid, RecommendationFeedbackState> FeedbackStates { get; } = [];
    public int DirtyNeeds { get; private set; }
    public int OwnNeedReads { get; private set; }

    public Task<StoredRecommendationSet?> NeedSetAsync(Guid need, Guid tenant, CancellationToken ct)
    {
        NeedSetReads++;
        return Task.FromResult(Set);
    }
    public Task<IReadOnlyList<RecommendationSetVersions>> VersionsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RecommendationSetVersions>>(Versions);
    public Task<IReadOnlySet<Guid>> ActiveMembersAsync(Guid tenant, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(ActiveMembers);
    public Task<IReadOnlyList<RecommendationSubjectCandidate>> MissingSetsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RecommendationSubjectCandidate>>(Missing);
    public Task<int> CreateAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct)
    {
        Created.AddRange(keys);
        return Task.FromResult(keys.Count);
    }
    public Task<int> MarkDirtyAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct)
    {
        MarkedDirty.AddRange(keys);
        return Task.FromResult(keys.Count);
    }
    public Task<IReadOnlyDictionary<Guid, RecommendationFeedbackState>> FeedbackAsync(Guid need, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, RecommendationFeedbackState>>(FeedbackStates);
    public Task<bool> SaveAsync(RecommendationKey key, long subjectVersion, string candidateSetVersion, Guid? runId, IReadOnlyList<RecommendedCompany> items, DateTimeOffset now, CancellationToken ct)
    {
        Saved.Add(key);
        SavedItemCounts.Add(items.Count);
        SavedDetails.Add((key, candidateSetVersion));
        return Task.FromResult(true);
    }
    public Task DeleteAsync(RecommendationKey key, CancellationToken ct) { Deleted.Add(key); return Task.CompletedTask; }
    public Task<IReadOnlyList<RecommendationKey>> DueAsync(DateTimeOffset now, int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<RecommendationKey>>([]);
    public Task<bool> ClaimAsync(RecommendationKey key, DateTimeOffset now, TimeSpan lease, CancellationToken ct)
    {
        Claims.Add((key, lease));
        return Task.FromResult(Claimable);
    }
    public Task FailAsync(RecommendationKey key, string code, DateTimeOffset now, CancellationToken ct) { Failures.Add((key, code)); return Task.CompletedTask; }
    public Task<int> MarkNeedDirtyAsync(Guid need, DateTimeOffset now, CancellationToken ct) { DirtyNeeds++; return Task.FromResult(1); }
    public Task<int> RecordRecommendedAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct) => Task.FromResult(0);
    public Task SetDismissedAsync(Guid need, Guid company, bool dismissed, DateTimeOffset now, CancellationToken ct)
    {
        Dismissals.Add((need, company, dismissed));
        var current = FeedbackStates.GetValueOrDefault(company) ?? new RecommendationFeedbackState(now, null);
        FeedbackStates[company] = current with { DismissedAt = dismissed ? now : null };
        return Task.CompletedTask;
    }
    public Task<int> MarkSeenAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct)
    {
        var copy = companies.ToArray();
        Seen.Add(copy);
        foreach (var company in copy)
        {
            var current = FeedbackStates.GetValueOrDefault(company) ?? new RecommendationFeedbackState(now, null);
            FeedbackStates[company] = current with { SeenAt = current.SeenAt ?? now };
        }
        return Task.FromResult(copy.Length);
    }
    public Task<PagedResult<BusinessNeed>> OwnScopedNeedsAsync(Guid company, Guid tenant, Pagination page, CancellationToken ct)
    {
        OwnNeedReads++;
        return Task.FromResult(new PagedResult<BusinessNeed>(OwnNeeds, page.Page, page.PageSize, OwnNeeds.Count));
    }
}
