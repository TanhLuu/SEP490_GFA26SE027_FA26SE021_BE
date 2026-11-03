using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicArticles;

namespace BizConnect.CommunityEvent.UnitTests.Features.PublicLanding.Queries;

// FN-044-01 List and view news details
public sealed class GetPublicArticlesTests
{
    [Fact, UnitCase("FN-044-01", "UTCID06", "B", Pre = "Valid stored state", Input = "GetPublicArticles: rejects Page Size Beyond Public Limit",
        Return = "No result; mutation is rejected", Exception = "ArgumentException")]
    public async Task FN044_01_UTCID06_RejectsPageSizeBeyondPublicLimit()
    {
        var store = new PublicLandingStore();

        await Assert.ThrowsAsync<ArgumentException>(() => new GetPublicArticlesQueryHandler(store).Handle(new(TestData.Tenant, 1, 31), default));
        Assert.Null(store.Page);
    }
}
