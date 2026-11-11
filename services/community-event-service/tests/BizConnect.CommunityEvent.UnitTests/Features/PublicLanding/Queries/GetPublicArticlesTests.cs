using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicArticles;

namespace BizConnect.CommunityEvent.UnitTests.Features.PublicLanding.Queries;

// FN-044-01 View news list and details
public sealed class GetPublicArticlesTests
{
    [Fact, UnitCase("FN-044-01", "UTCID04", "B", Pre = "Public landing page lists at most 30 articles per page", Input = "Page size 31",
        Return = "No page read", Exception = "ArgumentException")]
    public async Task FN044_01_UTCID04_RejectsPageSizeBeyondPublicLimit()
    {
        var store = new PublicLandingStore();

        await Assert.ThrowsAsync<ArgumentException>(() => new GetPublicArticlesQueryHandler(store).Handle(new(TestData.Tenant, 1, 31), default));
        Assert.Null(store.Page);
    }
}
