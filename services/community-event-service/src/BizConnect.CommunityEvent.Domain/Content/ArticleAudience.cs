namespace BizConnect.CommunityEvent.Domain.Content;

public sealed record AudienceTarget(string AudienceType, Guid AudienceId);

public sealed class ArticleAudience
{
    private ArticleAudience() { }
    public Guid ArticleAudienceId { get; private set; }
    public Guid ArticleId { get; private set; }
    public string AudienceType { get; private set; } = null!;
    public Guid AudienceId { get; private set; }

    public static ArticleAudience Create(Guid articleId, AudienceTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        ContentRules.Id(articleId);
        ContentRules.Id(target.AudienceId);
        if (target.AudienceType is not ("ACCOUNT" or "COMPANY" or "MEMBERSHIP_TIER" or "ORGANIZATION_UNIT"))
            throw new ArgumentException("Invalid audience type.");
        return new ArticleAudience
        {
            ArticleAudienceId = Guid.NewGuid(),
            ArticleId = articleId,
            AudienceType = target.AudienceType,
            AudienceId = target.AudienceId
        };
    }
}
