using BizConnect.B2BNetworking.Domain.Rules;

namespace BizConnect.B2BNetworking.Application.Features.Matching;
public static class MatchingEvidence
{
    public static MatchingSubject Subject(Domain.Entities.BusinessNeed need) => new("NEED", need.BusinessNeedId, need.Title,
        MatchingText.Limit(need.Description, 4000), need.NeedType.ToString(), need.Version, need.Trade(), need.Unit?.Name, need.PackContentUnit?.Name,
        need.ProductCategory?.Code, need.ProductCategory?.Name, need.ProductCategory?.Parent?.Name, need.ProductCategory?.Parent?.Code);
    public static MatchingPost? ExactPost(Guid? id, long? version, string direction, IReadOnlyList<MatchingPost>? posts) =>
        id is null || version is null ? null : posts?.FirstOrDefault(x => x.BusinessNeedId == id && x.SourceVersion == version
            && x.Direction == (direction == "BUY" ? "SELL" : "BUY"));
    public static RelatedBusinessPost? View(MatchingPost? post) => post is null ? null : new(post.BusinessNeedId, post.Title, post.Direction, post.Trade?.Specification, post.SourceVersion, post.Trade, post.UnitName);
    public static string? Text(MatchingPost? post) => post is null ? null : MatchingText.Limit($"Bài đăng liên quan: {post.BusinessNeedId:D}\n{post.Direction}: {post.Title}\n{post.Trade?.EvidenceText(post.UnitName, includeLocation: false, post.PackContentUnitName)}{post.Description}", 8000);
}
