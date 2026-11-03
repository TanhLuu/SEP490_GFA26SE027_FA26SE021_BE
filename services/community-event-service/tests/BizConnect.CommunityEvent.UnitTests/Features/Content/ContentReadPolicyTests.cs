using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content;

// FN-044-01 List and view news details
public sealed class ContentReadPolicyTests
{

    [Fact, UnitCase("FN-044-01", "UTCID01", "A", Pre = "Valid stored state", Input = "ContentReadPolicy: hides Cross Tenant Article",
        Return = "Hides Cross Tenant Article", Exception = "None")]
    public void FN044_01_UTCID01_HidesCrossTenantArticle()
    {
        var article = TestData.Article(ArticleStatus.PUBLISHED);
        var reader = ContentReaderContext.AccountOnly(Guid.NewGuid(), TestData.Account);

        Assert.False(ContentReadPolicy.CanRead(article, reader));
    }
}
