using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetAvailableArticles;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetAvailableArticles;

public sealed class GetAvailableArticlesQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    [Fact]
    public async Task ResolvesMembershipBeforePaging()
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
