using System.Text.RegularExpressions;
namespace BizConnect.B2BNetworking.Application.Matching;
public static class MatchingEvidence
{
    public static MatchingSubject Subject(Domain.BusinessNeed need) => new("NEED", need.BusinessNeedId, need.Title,
        MatchingText.Limit(need.Description, 4000), need.NeedType, need.Version, need.Trade, need.Unit?.Name);
    public static MatchingPost? RelatedPost(string query, string direction, IReadOnlyList<MatchingPost>? posts)
    {
        var wanted = direction == "BUY" ? "SELL" : "BUY";
        var terms = Words(query);
        return posts?.Where(x => x.Direction == wanted)
            .OrderByDescending(x => Words(x.Title + " " + x.Description).Count(terms.Contains))
            .ThenBy(x => x.BusinessNeedId).FirstOrDefault();
    }
    public static RelatedBusinessPost? View(MatchingPost? post) => post is null ? null : new(post.BusinessNeedId, post.Title, post.Direction);
    public static string? Text(MatchingPost? post) => post is null ? null : MatchingText.Limit($"Bài đăng liên quan: {post.BusinessNeedId:D}\n{post.Direction}: {post.Title}\n{post.Trade?.EvidenceText(post.UnitName)}{post.Description}", 8000);
    private static HashSet<string> Words(string text) => Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}]{2,}").Select(x => x.Value).ToHashSet(StringComparer.Ordinal);
}
