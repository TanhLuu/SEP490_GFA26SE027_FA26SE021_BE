namespace BizConnect.B2BNetworking.Application.Matching;

public sealed class MatchingLimits
{
    public int MaxCandidates { get; set; } = 100;
    public int DefaultTopK { get; set; } = 10;
    public int MaxTopK { get; set; } = 20;
    public int MaxTextCharacters { get; set; } = 2000;
    public int MaxRequirements { get; set; } = 20;
    public int MaxIndustriesPerCompany { get; set; } = 10;
    public int MaxCapabilitiesPerCompany { get; set; } = 10;
    public int TimeoutSeconds { get; set; } = 30;
    public void Validate()
    {
        if (MaxCandidates is < 1 or > 1000 || MaxTopK < 1 || MaxTopK > Math.Min(MaxCandidates, 100) ||
            DefaultTopK < 1 || DefaultTopK > MaxTopK || MaxTextCharacters is < 1 or > 20000 ||
            MaxRequirements is < 1 or > 100 || MaxIndustriesPerCompany is < 1 or > 100 ||
            MaxCapabilitiesPerCompany is < 1 or > 100 || TimeoutSeconds is < 1 or > 120)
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
public sealed record MatchingRequirement(string RequirementType, string RequirementText, bool IsMandatory);
public sealed record MatchingIndustry(Guid IndustryId, string IndustryName, bool IsPrimary);
public sealed record MatchingCapability(Guid CapabilityId, string Name, string Description);
public sealed record MatchingCompany(Guid CompanyId, string DisplayName, string Description, long SourceVersion,
    IReadOnlyList<MatchingIndustry> Industries, IReadOnlyList<MatchingCapability> Capabilities);
public sealed record MatchingSubject(string SubjectType, Guid SubjectId, string Title, string Description,
    string Classification, string Visibility, DateTimeOffset? ValidUntil, IReadOnlyList<MatchingRequirement> Requirements);
public sealed record MatchingContext(Guid TenantId, MatchingSubject Subject, int TopK, IReadOnlyList<MatchingCompany> Candidates);
// Conceptual Application boundary, NOT an invented AI HTTP DTO/route/authentication contract.
public sealed record AiCompanyRecommendation(Guid CompanyId, int Rank, double LexicalScore, string? Explanation = null);
public sealed record AiMatchingResult(Guid TenantId, string SubjectType, Guid SubjectId, IReadOnlyList<AiCompanyRecommendation> Items);
public interface IB2BMatchingAiClient
{
    Task<AiMatchingResult> RecommendCompaniesForNeedAsync(MatchingContext context, CancellationToken ct);
    Task<AiMatchingResult> RecommendCompaniesForOpportunityAsync(MatchingContext context, CancellationToken ct);
}
public interface IMatchingContextRepository
{
    Task<Domain.BusinessNeed?> NeedAsync(Guid company, Guid id, CancellationToken ct);
    Task<Domain.TradeOpportunity?> OpportunityAsync(Guid tenant, Guid id, CancellationToken ct);
    Task<bool> EligibleAsync(Guid tenant, Guid company, CancellationToken ct);
    Task<IReadOnlyList<MatchingCompany>> CandidatesAsync(Guid tenant, Guid? requester, MatchingLimits limits,
        IReadOnlyCollection<Guid>? restrictTo, CancellationToken ct);
}
public sealed record CompanyRecommendationView(Guid CompanyId, string DisplayName, string Description,
    IReadOnlyList<MatchingIndustry> Industries, IReadOnlyList<MatchingCapability> Capabilities, int Rank, double LexicalScore);
public sealed record RecommendationsView(Guid TenantId, string SubjectType, Guid SubjectId, string RankingMethod,
    string ExplanationStatus, IReadOnlyList<CompanyRecommendationView> Items);

