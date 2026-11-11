using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content;

// FN-044-01 View news list and details
public sealed class ContentReadPolicyTests
{

    [Fact, UnitCase("FN-044-01", "UTCID03", "A", Pre = "Published article of association T", Input = "Reader from another association",
        Return = "CanRead = false (article hidden)", Exception = "None")]
    public void FN044_01_UTCID03_HidesCrossTenantArticle()
    {
        var article = TestData.Article(ArticleStatus.PUBLISHED);
        var reader = ContentReaderContext.AccountOnly(Guid.NewGuid(), TestData.Account);

        Assert.False(ContentReadPolicy.CanRead(article, reader));
    }
}
