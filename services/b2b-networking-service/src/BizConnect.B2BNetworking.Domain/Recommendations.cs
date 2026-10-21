namespace BizConnect.B2BNetworking.Domain;

/// <summary>
/// Refresh state and last successful run of one persisted partner-recommendation list.
/// The list needs a refresh while <see cref="DirtySince"/> is set; a successful run stores the subject
/// and candidate-set versions it was computed from, so later changes are detected by comparison.
/// </summary>
public abstract class RecommendationSetState
{
    public DateTimeOffset? DirtySince { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }
    public string? LastErrorCode { get; private set; }
    public long? SubjectVersion { get; private set; }
    public string? CandidateSetVersion { get; private set; }
    public Guid? AiRecommendationRunId { get; private set; }
    public DateTimeOffset? GeneratedAt { get; private set; }
    public long Version { get; private set; }

    protected void Start(DateTimeOffset now) => DirtySince = now.ToUniversalTime();

    public bool IsDue(DateTimeOffset now) => DirtySince is not null &&
        (NextAttemptAt is null || NextAttemptAt <= now) && (LockedUntil is null || LockedUntil <= now);

    /// <summary>Requests a refresh. An already pending refresh keeps its retry schedule.</summary>
    public void MarkDirty(DateTimeOffset now)
    {
        if (DirtySince is not null) return;
        DirtySince = now.ToUniversalTime(); NextAttemptAt = null; Version++;
    }

    public void Claim(DateTimeOffset now, TimeSpan lease)
    {
        if (!IsDue(now)) throw new InvalidOperationException("Recommendation set is not due.");
        LockedUntil = (now + lease).ToUniversalTime(); Version++;
    }

    /// <summary>Keeps the previous results and schedules a retry; the list stays pending.</summary>
    public void Fail(string code, DateTimeOffset now, TimeSpan delay)
    {
        Attempts = Math.Min(Attempts + 1, 1000); NextAttemptAt = (now + delay).ToUniversalTime();
        LockedUntil = null; LastErrorCode = code.Length <= 80 ? code : code[..80]; Version++;
    }

    protected void Succeed(long subjectVersion, string candidateSetVersion, Guid? runId, DateTimeOffset now)
    {
        DirtySince = null; Attempts = 0; NextAttemptAt = null; LockedUntil = null; LastErrorCode = null;
        SubjectVersion = subjectVersion; CandidateSetVersion = candidateSetVersion; AiRecommendationRunId = runId;
        GeneratedAt = now.ToUniversalTime(); Version++;
    }

    /// <summary>Exponential retry delay: 2, 4, 8 … minutes, capped at one hour.</summary>
    public static TimeSpan Backoff(int attempts) => TimeSpan.FromMinutes(Math.Min(60, 1 << Math.Clamp(attempts + 1, 1, 6)));
}

public sealed record RecommendedCompany(Guid CompanyId, double LexicalScore, long CandidateSourceVersion, string ScoreKind = "LEXICAL_FTS", Guid? MatchedPostId = null, long? MatchedPostVersion = null);

/// <summary>Recommendations for one Business Need inside one association scope (BusinessNeedScope).</summary>
public sealed class NeedRecommendationSet : RecommendationSetState
{
    private NeedRecommendationSet() { }
    public Guid BusinessNeedId { get; private set; }
    public Guid TenantId { get; private set; }
    public List<NeedRecommendationItem> Items { get; private set; } = [];

    public static NeedRecommendationSet Create(Guid businessNeedId, Guid tenantId, DateTimeOffset now)
    {
        if (businessNeedId == Guid.Empty || tenantId == Guid.Empty) throw new ArgumentException("Recommendation subject is required.");
        var set = new NeedRecommendationSet { BusinessNeedId = businessNeedId, TenantId = tenantId };
        set.Start(now);
        return set;
    }

    public void Complete(long subjectVersion, string candidateSetVersion, Guid? runId,
        IReadOnlyList<RecommendedCompany> companies, DateTimeOffset now)
    {
        RecommendationItems.Replace(Items, companies, x => x.CompanyId, (x, c) => x.Update(c.LexicalScore, c.CandidateSourceVersion, c.ScoreKind, c.MatchedPostId, c.MatchedPostVersion),
            c => new NeedRecommendationItem(BusinessNeedId, TenantId, c.CompanyId, c.LexicalScore, c.CandidateSourceVersion, c.ScoreKind, c.MatchedPostId, c.MatchedPostVersion));
        Succeed(subjectVersion, candidateSetVersion, runId, now);
    }
}

public sealed class NeedRecommendationItem
{
    private NeedRecommendationItem() { }
    internal NeedRecommendationItem(Guid businessNeedId, Guid tenantId, Guid companyId, double score, long sourceVersion, string scoreKind = "LEXICAL_FTS", Guid? matchedPostId = null, long? matchedPostVersion = null)
    {
        BusinessNeedId = businessNeedId; TenantId = tenantId; CompanyId = companyId; Update(score, sourceVersion, scoreKind, matchedPostId, matchedPostVersion);
    }
    public Guid BusinessNeedId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid CompanyId { get; private set; }
    public string ScoreKind { get; private set; } = "LEXICAL_FTS";
    public double LexicalScore { get; private set; }
    public long CandidateSourceVersion { get; private set; }
    public Guid? MatchedPostId { get; private set; }
    public long? MatchedPostVersion { get; private set; }
    internal void Update(double score, long sourceVersion, string scoreKind = "LEXICAL_FTS", Guid? matchedPostId = null, long? matchedPostVersion = null) { if (scoreKind is not ("LEXICAL_FTS" or "EMBEDDING_COSINE")) throw new ArgumentException("Invalid recommendation score kind."); MatchedPostId = matchedPostId; MatchedPostVersion = matchedPostVersion; ScoreKind = scoreKind; LexicalScore = score; CandidateSourceVersion = sourceVersion; }
}

/// <summary>
/// Owner feedback about one recommended partner for one need, independent of runs and associations:
/// when it was first recommended, when the owner saw it (in-app "new" notification) and whether it was dismissed.
/// </summary>
public sealed class NeedRecommendationFeedback
{
    private NeedRecommendationFeedback() { }
    public Guid BusinessNeedId { get; private set; }
    public Guid RecommendedCompanyId { get; private set; }
    public DateTimeOffset FirstRecommendedAt { get; private set; }
    public DateTimeOffset? DismissedAt { get; private set; }
    public DateTimeOffset? SeenAt { get; private set; }

    public static NeedRecommendationFeedback Create(Guid businessNeedId, Guid companyId, DateTimeOffset now) =>
        businessNeedId == Guid.Empty || companyId == Guid.Empty
            ? throw new ArgumentException("Recommendation feedback subject is required.")
            : new() { BusinessNeedId = businessNeedId, RecommendedCompanyId = companyId, FirstRecommendedAt = now.ToUniversalTime() };

    public void Dismiss(DateTimeOffset now) => DismissedAt ??= now.ToUniversalTime();
    public void Restore() => DismissedAt = null;
    public void MarkSeen(DateTimeOffset now) => SeenAt ??= now.ToUniversalTime();
}

internal static class RecommendationItems
{
    // In-place diff keeps one tracked instance per key (no delete+insert of the same primary key).
    public static void Replace<TItem>(List<TItem> items, IReadOnlyList<RecommendedCompany> companies, Func<TItem, Guid> key,
        Action<TItem, RecommendedCompany> update, Func<RecommendedCompany, TItem> create)
    {
        if (companies.Select(x => x.CompanyId).Distinct().Count() != companies.Count || companies.Any(x => x.CompanyId == Guid.Empty ||
            !double.IsFinite(x.LexicalScore) || x.LexicalScore < 0))
            throw new ArgumentException("Invalid recommended companies.");
        var desired = companies.ToDictionary(x => x.CompanyId);
        items.RemoveAll(x => !desired.ContainsKey(key(x)));
        foreach (var item in items) update(item, desired[key(item)]);
        foreach (var company in companies.Where(c => !items.Any(x => key(x) == c.CompanyId))) items.Add(create(company));
    }
}
