using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.RecordArticleRead;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.RecordArticleRead;

public sealed class RecordArticleReadCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    [Fact]
    public async Task RecordsOneReaderOnly()
    {
        var a = TestData.Article(ArticleStatus.PUBLISHED);
        requests.Returns(a);
        var h = new RecordArticleReadCommandHandler(requests, store, clock, actor);

        await h.Handle(new(TestData.Tenant, a.ArticleId), default);
        await h.Handle(new(TestData.Tenant, a.ArticleId), default);

        Assert.Single(store.Reads);
        Assert.Equal(2, requests.Calls.Count);
    }
}
