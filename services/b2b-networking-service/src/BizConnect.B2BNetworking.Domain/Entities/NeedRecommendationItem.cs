
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class NeedRecommendationItem
{
    public Guid BusinessNeedId { get; set; }
    public Guid TenantId { get; set; }
    public Guid CompanyId { get; set; }
    public string ScoreKind { get; set; } = "LEXICAL_FTS";
    public double LexicalScore { get; set; }
    public long CandidateSourceVersion { get; set; }
    public Guid? MatchedPostId { get; set; }
    public long? MatchedPostVersion { get; set; }
}
