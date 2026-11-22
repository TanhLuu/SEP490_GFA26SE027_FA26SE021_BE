namespace BizConnect.CommunityEvent.Application.Features.Announcements;
/// <summary>In-app text for a published article: members see what the article is about before opening it.</summary>
public static class ArticleNoticeText
{
    private const int TitleLimit = 300, BodyLimit = 200;
    public const string FallbackBody = "Mở tin tức để xem bài viết mới của hiệp hội.";

    public static string Title(string articleTitle) => Cut("Tin mới: " + articleTitle.Trim(), TitleLimit);

    public static string Body(string? summary) => string.IsNullOrWhiteSpace(summary) ? FallbackBody : Cut(summary.Trim(), BodyLimit);

    private static string Cut(string value, int limit) => value.Length <= limit ? value : value[..(limit - 3)] + "...";
}
