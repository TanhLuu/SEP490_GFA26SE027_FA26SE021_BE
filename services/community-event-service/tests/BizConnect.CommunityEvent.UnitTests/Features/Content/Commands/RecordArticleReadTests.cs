using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.RecordArticleRead;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-044-02 Download attachments and record reads
public sealed class RecordArticleReadTests
{
    private readonly ContentStore store = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    [Fact, UnitCase("FN-044-02", "UTCID01", "N", Pre = "Valid stored state", Input = "RecordArticleRead: records One Reader Only",
        Return = "Records One Reader Only", Exception = "None")]
    public async Task FN044_02_UTCID01_RecordsOneReaderOnly()
    {
        var a = TestData.Article(ArticleStatus.PUBLISHED);
        requests.Returns(a);
        var h = new RecordArticleReadCommandHandler(requests, store, clock, actor);

        await h.Handle(new(TestData.Tenant, a.ArticleId), default);
        await h.Handle(new(TestData.Tenant, a.ArticleId), default);

        Assert.Single(store.Reads);
        Assert.Equal(2, requests.Calls.Count);
    }

    [Fact, UnitCase("FN-044-02", "UTCID02", "A", Pre = "Valid stored state", Input = "RecordArticleRead: does Not Record Denied Read",
        Return = "No result; mutation is rejected", Exception = "NotFoundException")]
    public async Task FN044_02_UTCID02_DoesNotRecordDeniedRead()
    {
        requests.Failure = new NotFoundException();

        await Assert.ThrowsAsync<NotFoundException>(() => new RecordArticleReadCommandHandler(requests, store, clock, actor).Handle(new(TestData.Tenant, Guid.NewGuid()), default));
        Assert.Empty(store.Reads);
    }
}
