using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticles;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-01 View news list and details
public sealed class GetAvailableArticlesTests
{
    private readonly ContentStore store = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    [Fact, UnitCase("FN-044-01", "UTCID02", "N", Pre = "Published MEMBERS_ONLY article; reader is an active member", Input = "Member lists available articles",
        Return = "Membership resolved once before paging; article listed", Exception = "None")]
    public async Task FN044_01_UTCID02_ResolvesMembershipBeforePaging()
    {
        store.Articles.Add(TestData.Article(ArticleStatus.PUBLISHED, ContentVisibility.MEMBERS_ONLY));
        var reader = new ContentReaderContext(TestData.Tenant, TestData.Account, TestData.Company, true, true, []);
        requests.Returns(reader);

        var result = await new GetAvailableArticlesQueryHandler(requests, store, actor).Handle(new(TestData.Tenant, new()), default);

        Assert.Single(result.Items);
        Assert.Same(reader, store.LastReader);
        Assert.Single(requests.Calls);
    }
}
