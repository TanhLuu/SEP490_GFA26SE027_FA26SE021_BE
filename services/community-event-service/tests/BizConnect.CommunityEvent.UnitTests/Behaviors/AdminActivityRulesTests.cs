using BizConnect.CommunityEvent.Application.Behaviors;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Behaviors;

// FN-060-01 Look up activity logs (administrative changes recorded for the log)
/// <summary>Publishing and deleting news are recorded in the association's audit log.</summary>
public sealed class AdminActivityRulesTests
{
    [Fact, UnitCase("FN-060-01", "UTCID06", "N", Pre = "Association Admin publishes, then deletes an article", Input = "PublishArticleCommand, DeleteArticleCommand",
        Return = "Article_PUBLISHED and Article_DELETED with the article id and association")]
    public void FN060_01_UTCID06_PublicationAndHardDeleteAreRecorded()
    {
        var article = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        Assert.Equal(new AdminActivityEntry("Article_PUBLISHED", "Article", article, tenant), AdminActivityRules.Describe(new PublishArticleCommand(tenant, article, 1), null));
        Assert.Equal(new AdminActivityEntry("Article_DELETED", "Article", article, tenant), AdminActivityRules.Describe(new DeleteArticleCommand(tenant, article, 1), null));
    }
}
