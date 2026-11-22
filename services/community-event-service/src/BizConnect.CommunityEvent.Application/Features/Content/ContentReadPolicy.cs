using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Application.Features.Content;
public static class ContentReadPolicy
{
    public static bool NeedsVerification(Article article) => article.Visibility == ContentVisibility.MEMBERS_ONLY;
    public static bool CanRead(Article article, ContentReaderContext reader)
    {
        if (article.TenantId != reader.TenantId || article.Status != ArticleStatus.PUBLISHED)
            return false;
        return article.Visibility switch
        {
            ContentVisibility.PUBLIC => true,
            ContentVisibility.MEMBERS_ONLY => reader.ActiveMembership,
            _ => false
        };
    }
}
