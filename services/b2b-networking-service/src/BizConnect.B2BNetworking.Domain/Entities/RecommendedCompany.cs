
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed record RecommendedCompany(Guid CompanyId, double LexicalScore, long CandidateSourceVersion, string ScoreKind = "LEXICAL_FTS", Guid? MatchedPostId = null, long? MatchedPostVersion = null);
