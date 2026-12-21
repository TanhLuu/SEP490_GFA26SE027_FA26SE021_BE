using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.ReadArticle;

/// <summary>Article visibility depends on publication state and the reader's access.</summary>
[Trait("Scope", "Core")]
public sealed class ReadArticleQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    private Task<Article> Read(ReadArticleQuery request, CancellationToken ct = default) =>
        new ReadArticleQueryHandler(requests, store, access, actor).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task ReadsPublishedPublicWithoutMembershipLookup()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);

        var result = await Read(new(TestData.Tenant, a.ArticleId, false, false));

        Assert.Equal(a.ArticleId, result.ArticleId);
        Assert.Empty(requests.Calls);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task VisitorCannotReadMembersOnlyArticle()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED, ContentVisibility.MEMBERS_ONLY);
        return Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.Tenant, a.ArticleId, false, true)));
    }
}
