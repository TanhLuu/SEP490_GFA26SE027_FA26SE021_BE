namespace BizConnect.CommunityEvent.Domain.Content;

public sealed record MediaMetadata([property: System.Text.Json.Serialization.JsonRequired] ArticleMediaType MediaType, string? FileName = null, string? ObjectKey = null,
    string? ExternalUrl = null, int SortOrder = 0);

public sealed class ArticleMedia
{
    private ArticleMedia() { }
    public Guid ArticleMediaId { get; private set; }
    public Guid ArticleId { get; private set; }
    public ArticleMediaType MediaType { get; private set; }
    public string? FileName { get; private set; }
    public string? ObjectKey { get; private set; }
    public string? ExternalUrl { get; private set; }
    public int SortOrder { get; private set; }

    public static ArticleMedia Create(Guid articleId, MediaMetadata data)
    {
        ArgumentNullException.ThrowIfNull(data);
        ContentRules.Id(articleId);
        ContentRules.OptionalText(data.FileName, 255);
        ContentRules.OptionalText(data.ObjectKey, 500);
        ContentRules.OptionalText(data.ExternalUrl, 1000);
        if (data.SortOrder < 0) throw new ArgumentException("Sort order cannot be negative.");
        if (data.MediaType is ArticleMediaType.IMAGE or ArticleMediaType.FILE)
        {
            // Opaque relative storage keys only: no URLs, traversal, data/base64 sources or signed query strings.
            var key = ContentRules.Text(data.ObjectKey, 500);
            if (data.ExternalUrl is not null || key.StartsWith('/') || key.Contains('\\') ||
                key.Contains(':') || key.Contains('?') || key.Contains('#') ||
                key.Any(char.IsControl) || key.Any(char.IsWhiteSpace) || key.Contains('%') ||
                key.Split('/').Any(segment => segment is "" or "." or ".."))
                throw new ArgumentException("Invalid object storage reference.");
        }
        else if (data.MediaType == ArticleMediaType.VIDEO_LINK)
        {
            if (data.ObjectKey is not null || !Uri.TryCreate(data.ExternalUrl, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
                throw new ArgumentException("An HTTPS video URL is required.");
        }
        else throw new ArgumentException("Invalid media type.");
        return new ArticleMedia
        {
            ArticleMediaId = Guid.NewGuid(),
            ArticleId = articleId,
            MediaType = data.MediaType,
            FileName = data.FileName,
            ObjectKey = data.ObjectKey,
            ExternalUrl = data.ExternalUrl,
            SortOrder = data.SortOrder
        };
    }
}
