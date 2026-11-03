using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-02 Download attachments and record reads
public sealed class ReadArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    private Task<Article> Read(ReadArticleQuery request, CancellationToken ct = default) =>
        new ReadArticleQueryHandler(requests, store, access, actor).Handle(request, ct);

    [Fact, UnitCase("FN-044-02", "UTCID06", "N", Pre = "Valid stored state", Input = "ReadArticle: reads Published Public Without Membership Lookup",
        Return = "Reads Published Public Without Membership Lookup", Exception = "None")]
    public async Task FN044_02_UTCID06_ReadsPublishedPublicWithoutMembershipLookup()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);

        var result = await Read(new(TestData.Tenant, a.ArticleId, false, false));

        Assert.Equal(a.ArticleId, result.ArticleId);
        Assert.Empty(requests.Calls);
    }
}
