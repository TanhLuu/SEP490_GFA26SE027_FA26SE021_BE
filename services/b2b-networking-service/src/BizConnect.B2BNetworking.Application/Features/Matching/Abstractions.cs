using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Rules;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BizConnect.B2BNetworking.Application.Features.Matching;

public sealed class MatchingLimits
{
    /// <summary>Safety cap on eligible members of one association considered for matching.</summary>
    public int MaxCandidates { get; set; } = 5000;
    public int DefaultTopK { get; set; } = 10;
    public int MaxTopK { get; set; } = 20;
    public int MaxTextCharacters { get; set; } = 2000;
    public int MaxIndustriesPerCompany { get; set; } = 10;
    public int TimeoutSeconds { get; set; } = 180;
    /// <summary>How long an owner waiting on the page waits for the AI Service before the basic ranking answers.</summary>
    public int InteractiveTimeoutSeconds { get; set; } = 30;
    /// <summary>After an AI Service failure, matching uses the basic ranking without calling it again for this long.</summary>
    public int AiRetryAfterSeconds { get; set; } = 120;
    /// <summary>While AI is switched off, background runs ask it again only after this long (an owner's refresh always asks).</summary>
    public int AiOffRecheckSeconds { get; set; } = 600;
    /// <summary>How many of the most relevant recommendations a sourcing or distribution plan may combine.</summary>
    public int SupplyPlanCandidates { get; set; } = 10;
    public void Validate()
    {
        if (MaxCandidates is < 1 or > 20000 || MaxTopK < 1 || MaxTopK > Math.Min(MaxCandidates, 100) ||
            DefaultTopK < 1 || DefaultTopK > MaxTopK || MaxTextCharacters is < 1 or > 20000 ||
            SupplyPlanCandidates < 1 || SupplyPlanCandidates > MaxTopK ||
            MaxIndustriesPerCompany is < 1 or > 100 ||
            TimeoutSeconds is < 1 or > 300 || InteractiveTimeoutSeconds < 1 || InteractiveTimeoutSeconds > TimeoutSeconds ||
            AiRetryAfterSeconds is < 0 or > 3600 || AiOffRecheckSeconds is < 30 or > 86400)
            throw new InvalidOperationException("Invalid Matching implementation limits.");
    }
    public int TopK(int? requested)
    {
        var k = requested ?? DefaultTopK;
        if (k < 1 || k > MaxTopK) throw new RequestFailure(400, "INVALID_MATCHING_TOP_K");
        return k;
    }
    public string Text(string? value)
    {
        var text = value ?? "";
        if (text.Length <= MaxTextCharacters) return text;
        var length = MaxTextCharacters;
        if (char.IsHighSurrogate(text[length - 1])) length--;
        return text[..length];
    }
}
public sealed record MatchingIndustry(Guid IndustryId, string IndustryName);
public sealed record MatchingCompany(Guid CompanyId, string DisplayName, string Description, long SourceVersion,
    IReadOnlyList<MatchingIndustry> Industries,
    IReadOnlyList<MatchingPost>? Posts = null);
public sealed record MatchingPost(Guid BusinessNeedId, string Direction, string Title, string Description, Domain.Entities.BusinessNeedTradeDetails? Trade = null, string? UnitName = null, long SourceVersion = 0,
    string? PackContentUnitName = null, string? CategoryCode = null, string? CategoryName = null,
    string? ParentCategoryName = null, string? ParentCategoryCode = null);
/// <param name="Specification">The partner's own product specification, shown beside the subject's; its measured values are compared as the SPEC trade condition.</param>
/// <param name="Trade">The terms the partner published, so the owner sees price and quantity without opening the post.</param>
public sealed record RelatedBusinessPost(Guid BusinessNeedId, string Title, string Direction, string? Specification = null, long SourceVersion = 0,
    Domain.Entities.BusinessNeedTradeDetails? Trade = null, string? UnitName = null);
/// <summary>A catalog unit with its standard conversion (one unit = <paramref name="FactorToBase"/> base units).</summary>
public sealed record MatchingUnit(Guid UnitId, string Name, Guid? BaseUnitId = null, decimal? FactorToBase = null);
/// <param name="SubjectVersion">BusinessNeed.Version: changes whenever the post changes.</param>
public sealed record MatchingSubject(string SubjectType, Guid SubjectId, string Title, string Description,
    string Classification,
    long SubjectVersion = 0, Domain.Entities.BusinessNeedTradeDetails? Trade = null, string? UnitName = null, string? PackContentUnitName = null,
    string? CategoryCode = null, string? CategoryName = null, string? ParentCategoryName = null, string? ParentCategoryCode = null);
/// <summary>
/// One matching request. <paramref name="Candidates"/> are the members that may be recommended for this subject;
/// <paramref name="Excluded"/> are other eligible members of the association that must not be recommended for it
/// (the need owner, blocked or dismissed partners). Both are projected to AI so the association's candidate pool
/// stays complete; only <paramref name="Candidates"/> can be returned. <paramref name="Units"/> is the unit catalog used
/// to compare quantities and prices in different units.
/// </summary>
public sealed record MatchingContext(Guid TenantId, MatchingSubject Subject, int TopK, IReadOnlyList<MatchingCompany> Candidates,
    IReadOnlyList<MatchingCompany>? Excluded = null, string? CandidateSetVersion = null, Guid? OwnerCompanyId = null,
    IReadOnlyDictionary<Guid, MatchingUnit>? Units = null)
{
    public IReadOnlyList<MatchingCompany> ExcludedCompanies => Excluded ?? [];
    public IReadOnlyDictionary<Guid, MatchingUnit> UnitCatalog => Units ?? UnitConversion.NoUnits;
}
// Application boundary; Infrastructure.Matching.AiB2BMatchingClient maps it to the AI Service internal matching API.
public sealed record AiCompanyRecommendation(Guid CompanyId, int Rank, double LexicalScore, string? Explanation = null, Guid? RecommendationResultId = null, string ScoreKind = "LEXICAL_FTS", Guid? MatchedPostId = null, long? MatchedPostVersion = null);
public sealed record RecommendationExplanationView(string ExplanationText, bool Duplicate);
public sealed record AiMatchingResult(Guid TenantId, string SubjectType, Guid SubjectId, IReadOnlyList<AiCompanyRecommendation> Items,
    Guid? RecommendationRunId = null);
public interface IB2BMatchingAiClient
{
    Task<AiMatchingResult> RecommendCompaniesForNeedAsync(MatchingContext context, CancellationToken ct);
    Task<RecommendationExplanationView> ExplainAsync(MatchingContext context, Guid company, Guid matchedPostId, long matchedPostVersion, Guid clientRequestId, CancellationToken ct) =>
        throw new RequestFailure(503, "AI_EXPLANATION_UNAVAILABLE");
}
public interface IMatchingContextStore
{
    Task<Domain.Entities.BusinessNeed?> NeedAsync(Guid company, Guid id, CancellationToken ct);
    Task<Domain.Entities.BusinessNeed?> NeedByIdAsync(Guid id, CancellationToken ct);
    Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct);
    /// <summary>Every eligible member of the association (active company, visible profile, active membership), ordered by id.</summary>
    Task<IReadOnlyList<MatchingCompany>> TenantCandidatesAsync(Guid tenant, MatchingLimits limits,
        IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct);
    /// <summary>Companies a need's owner must not be offered: itself, blocked partners and partners dismissed for this need.</summary>
    Task<IReadOnlySet<Guid>> ExcludedForNeedAsync(Guid owner, Guid need, CancellationToken ct);
    /// <summary>The whole unit catalog with standard conversions (a small table, read in one query).</summary>
    Task<IReadOnlyDictionary<Guid, MatchingUnit>> UnitsAsync(CancellationToken ct);
}
/// <param name="Conditions">Trade terms compared with <paramref name="RelatedPost"/>; kept apart from the relevance score.</param>
public sealed record CompanyRecommendationView(Guid CompanyId, string DisplayName, string Description,
    IReadOnlyList<MatchingIndustry> Industries, int Rank, double LexicalScore, string ScoreKind = "LEXICAL_FTS", RelatedBusinessPost? RelatedPost = null,
    IReadOnlyList<TradeCondition>? Conditions = null);
/// <param name="SupplyPlan">Advisory sourcing (BUY) or distribution (SELL) plan over the most relevant items; null when not computed.</param>
public sealed record RecommendationsView(Guid TenantId, string SubjectType, Guid SubjectId, string RankingMethod,
    string ExplanationStatus, IReadOnlyList<CompanyRecommendationView> Items, SupplyPlanView? SupplyPlan = null);

/// <summary>Text projected to the AI Service; shared by the AI client and change detection.</summary>
public static class MatchingText
{
    public const string RecommendationVersionPrefix = "product1.";
    /// <summary>A list ranked by <see cref="BasicMatching"/> while the AI Service was unavailable, for the same candidate set.</summary>
    public const string BasicVersionPrefix = "basic2.";

    public static bool IsVerified(string? candidateSetVersion) =>
        candidateSetVersion?.StartsWith(RecommendationVersionPrefix, StringComparison.Ordinal) == true;
    public static bool IsBasic(string? candidateSetVersion) =>
        candidateSetVersion?.StartsWith(BasicVersionPrefix, StringComparison.Ordinal) == true ||
        candidateSetVersion?.StartsWith("basic1.", StringComparison.Ordinal) == true;
    /// <summary>The basic list's version of a verified candidate-set version: same hash, so sweeps still detect changes.</summary>
    public static string? BasicVersion(string? verified) => IsVerified(verified)
        ? BasicVersionPrefix + verified![RecommendationVersionPrefix.Length..] : verified;

    /// <summary>Company header only. Posts are projected separately, so no aggregate text limit drops later posts.</summary>
    public static string Profile(MatchingCompany company)
    {
        var text = new StringBuilder(company.DisplayName);
        foreach (var industry in company.Industries) text.Append("\nNgành nghề: ").Append(industry.IndustryName);
        if (!string.IsNullOrWhiteSpace(company.Description)) text.Append("\nGiới thiệu: ").Append(company.Description.Trim());
        return text.ToString();
    }

    public static string Post(MatchingPost post) =>
        $"{post.Direction}: {post.Title}\n{Category(post.CategoryName, post.ParentCategoryName)}Quy cách sản phẩm: {post.Trade?.Specification}\n{post.Description}";

    public static string Query(MatchingSubject subject)
    {
        var text = new StringBuilder(subject.Title).Append('\n').Append(subject.Classification).Append('\n');
        text.Append(Category(subject.CategoryName, subject.ParentCategoryName));
        text.Append("Quy cách sản phẩm: ").Append(subject.Trade?.Specification).Append('\n').Append(subject.Description);
        return Limit(text.ToString(), 8000);
    }

    /// <summary>Changes when the company's projected profile text changes.</summary>
    public static string ProfileVersion(MatchingCompany company) => $"profile10.{company.SourceVersion}.{Hash(Profile(company) + string.Concat((company.Posts ?? []).OrderBy(x => x.BusinessNeedId)
            .Select(x => $"\n{x.BusinessNeedId:D}:{x.SourceVersion}:{x.ParentCategoryCode}:{x.CategoryCode}:{Post(x)}")))[..16]}";

    /// <summary>Fewer meaningful words than this in a post's own title and description: it is not sent for ranking.</summary>
    public const int MinMeaningfulWords = 3;

    /// <summary>
    /// Whether the post says something of its own. A category alone would rank every post of that category near the top,
    /// so a title and description such as "1231312311" / "SDFCGVHBJNKML" get no recommendations. A word counts when it has
    /// at least two letters including a vowel (Vietnamese marks ignored); digits and consonant runs do not.
    /// </summary>
    public static bool Meaningful(MatchingSubject subject) =>
        Regex.Matches($"{subject.Title} {subject.Description}".Normalize(NormalizationForm.FormD), @"[\p{L}\p{M}]+")
            .Count(x => x.Value.Count(char.IsLetter) >= 2 && x.Value.Any(c => "aeiouyAEIOUY".Contains(c))) >= MinMeaningfulWords;

    private static string Category(string? name, string? parent) => string.IsNullOrWhiteSpace(name) ? "" :
        $"Danh mục: {(string.IsNullOrWhiteSpace(parent) ? "" : parent + " › ")}{name}\n";

    /// <summary>
    /// Identity of everything a subject's ranking depends on besides the subject itself: the association's eligible
    /// members with their profile versions, and the companies excluded for the subject.
    /// </summary>
    public static string CandidateSetVersion(IEnumerable<MatchingCompany> tenantCandidates, IEnumerable<Guid> excluded)
    {
        // Re-evaluate cached lists after changing trade normalization and pair verification.
        var text = new StringBuilder("core-product-v6\n");
        foreach (var company in tenantCandidates.OrderBy(x => x.CompanyId))
            text.Append(company.CompanyId.ToString("N")).Append(':').Append(ProfileVersion(company)).Append('\n');
        text.Append('|');
        foreach (var id in excluded.Distinct().Order()) text.Append(id.ToString("N")).Append('\n');
        // Fits the existing 64-character column and identifies verified-product rankings.
        return RecommendationVersionPrefix + Hash(text.ToString())[..55];
    }

    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    public static string Limit(string value, int max)
    {
        if (value.Length <= max) return value;
        var length = char.IsHighSurrogate(value[max - 1]) ? max - 1 : max;
        return value[..length];
    }
}
