using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations;

public sealed class RecommendationRefreshOptions
{
    /// <summary>Runs the background refresh worker in this process.</summary>
    public bool Enabled { get; set; } = true;
    public int PollSeconds { get; set; } = 10;
    public int SweepSeconds { get; set; } = 60;
    public int BatchSize { get; set; } = 20;
    public int LeaseSeconds { get; set; } = 300;
    /// <summary>Lists older than this are recomputed even without a detected change (e.g. after an AI data reset).</summary>
    public int MaxAgeHours { get; set; } = 24;
    /// <summary>How often the Company directory projection is pulled for background change detection.</summary>
    public int DirectoryRefreshMinutes { get; set; } = 10;
    /// <summary>A list ranked without the AI Service is recomputed after this long to upgrade it once AI is back.</summary>
    public int BasicUpgradeMinutes { get; set; } = 15;
    public void Validate()
    {
        if (PollSeconds is < 1 or > 3600 || SweepSeconds is < 5 or > 86400 || BatchSize is < 1 or > 500 ||
            LeaseSeconds is < 30 or > 3600 || MaxAgeHours is < 1 or > 720 || DirectoryRefreshMinutes is < 1 or > 1440 ||
            BasicUpgradeMinutes is < 1 or > 1440)
            throw new InvalidOperationException("Invalid PartnerRecommendations options.");
    }
}

/// <summary>Identifies the persisted recommendations for one Business post in one association.</summary>
public sealed record RecommendationKey(string SubjectType, Guid SubjectId, Guid TenantId)
{
    public const string Need = "NEED";
}

public sealed record StoredRecommendationSet(DateTimeOffset? DirtySince, string? LastErrorCode, DateTimeOffset? GeneratedAt,
    IReadOnlyList<RecommendedCompany> Items, long? SubjectVersion = null, string? CandidateSetVersion = null);

/// <summary>Stored versions of one list plus the current state of its subject, for change detection.</summary>
public sealed record RecommendationSetVersions(RecommendationKey Key, bool Dirty, long? SubjectVersion, string? CandidateSetVersion,
    DateTimeOffset? GeneratedAt, RecommendationSubjectState? Subject);

/// <summary>Current subject facts needed to decide eligibility without loading the aggregate.</summary>
/// <param name="RequiredUntil">End of the post's delivery window: after it nobody can still trade on the post.</param>
public sealed record RecommendationSubjectState(Guid? OwnerCompanyId, string Status, long Version, string NeedType, DateTimeOffset? ExpiresAt = null,
    DateTimeOffset? RequiredUntil = null);

public sealed record RecommendationSubjectCandidate(RecommendationKey Key, RecommendationSubjectState Subject);

public interface IRecommendationStore
{
    Task<StoredRecommendationSet?> NeedSetAsync(Guid need, Guid tenant, CancellationToken ct);

    /// <summary>Stores a successful run; creates the list when missing. Returns false on a lost concurrent update.</summary>
    Task<bool> SaveAsync(RecommendationKey key, long subjectVersion, string candidateSetVersion, Guid? runId,
        IReadOnlyList<RecommendedCompany> items, DateTimeOffset now, CancellationToken ct);
    Task DeleteAsync(RecommendationKey key, CancellationToken ct);

    Task<IReadOnlyList<RecommendationKey>> DueAsync(DateTimeOffset now, int limit, CancellationToken ct);
    Task<bool> ClaimAsync(RecommendationKey key, DateTimeOffset now, TimeSpan lease, CancellationToken ct);
    Task FailAsync(RecommendationKey key, string code, DateTimeOffset now, CancellationToken ct);
    Task<int> MarkDirtyAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct);
    Task<int> MarkNeedDirtyAsync(Guid need, DateTimeOffset now, CancellationToken ct);

    /// <summary>ACTIVE post scopes that have no list yet.</summary>
    Task<IReadOnlyList<RecommendationSubjectCandidate>> MissingSetsAsync(CancellationToken ct);
    Task<int> CreateAsync(IReadOnlyCollection<RecommendationKey> keys, DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<RecommendationSetVersions>> VersionsAsync(CancellationToken ct);
    /// <summary>Companies with an ACTIVE status and an ACTIVE membership in the tenant (owner eligibility).</summary>
    Task<IReadOnlySet<Guid>> ActiveMembersAsync(Guid tenant, CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, RecommendationFeedbackState>> FeedbackAsync(Guid need, CancellationToken ct);
    /// <summary>Records first-recommendation time for newly recommended partners; returns how many are new.</summary>
    Task<int> RecordRecommendedAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct);
    Task SetDismissedAsync(Guid need, Guid company, bool dismissed, DateTimeOffset now, CancellationToken ct);
    /// <summary>Marks only the displayed, eligible partners as seen; returns how many changed.</summary>
    Task<int> MarkSeenAsync(Guid need, IReadOnlyCollection<Guid> companies, DateTimeOffset now, CancellationToken ct);

    /// <summary>The company's ACTIVE, effective posts explicitly scoped to the tenant, newest first.</summary>
    Task<PagedResult<BusinessNeed>> OwnScopedNeedsAsync(Guid company, Guid tenant, Pagination page, CancellationToken ct);
}

public sealed record RecommendationFeedbackState(DateTimeOffset FirstRecommendedAt, DateTimeOffset? SeenAt, DateTimeOffset? DismissedAt = null);

/// <summary>In-app notification that new partners were recommended for a need (no names or scores).</summary>
public interface IRecommendationNotifier
{
    Task NewRecommendationsAsync(Guid ownerCompanyId, Guid businessNeedId, Guid tenantId, int newCount, CancellationToken ct);
}

/// <param name="IsNew">Recommended for the need and not yet seen by the owner (need lists only).</param>
public sealed record StoredCompanyRecommendationView(Guid CompanyId, string DisplayName, string Description,
    IReadOnlyList<MatchingIndustry> Industries, int Rank, double LexicalScore,
    DateTimeOffset? FirstRecommendedAt, bool IsNew, string ScoreKind = "LEXICAL_FTS", RelatedBusinessPost? RelatedPost = null,
    IReadOnlyList<TradeCondition>? Conditions = null);

/// <param name="Status">READY when a list has been generated, PENDING while the first run is outstanding.</param>
/// <param name="Refreshing">A newer list is being computed (the subject or association members changed).</param>
/// <param name="LastErrorCode">Why the latest refresh attempt failed; the previous list is still shown.</param>
/// <param name="SupplyPlan">Advisory sourcing (BUY) or distribution (SELL) plan over the valid stored items; null while PENDING.</param>
public sealed record StoredRecommendationsView(Guid TenantId, string SubjectType, Guid SubjectId, string RankingMethod,
    string ExplanationStatus, string Status, DateTimeOffset? GeneratedAt, bool Refreshing, string? LastErrorCode,
    IReadOnlyList<StoredCompanyRecommendationView> Items, SupplyPlanView? SupplyPlan = null);

public sealed record NeedRecommendationsSummary(Guid BusinessNeedId, string Title, string NeedType, int NewCount,
    StoredRecommendationsView Recommendations);
/// <param name="NewCount">Visible recommended partners the owner has not seen yet, across its needs in the association.</param>
public sealed record NewRecommendationsCountView(Guid TenantId, int NewCount, int NeedCount);
