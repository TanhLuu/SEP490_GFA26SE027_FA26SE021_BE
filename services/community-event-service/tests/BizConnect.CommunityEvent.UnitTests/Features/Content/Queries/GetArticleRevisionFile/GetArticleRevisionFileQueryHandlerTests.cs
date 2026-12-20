using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisionFile;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetArticleRevisionFile;

public sealed class GetArticleRevisionFileQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestRequests requests = new();

    private Task<ArticleFileDownload> Read(Guid article, Guid revision, Guid file) =>
        new GetArticleRevisionFileQueryHandler(requests, store, store).Handle(new(TestData.Tenant, article, revision, file), default);

    private async Task<Guid> Uploaded(string name)
    {
        var id = Guid.NewGuid();
        await store.AddFileAsync(new ArticleFile { FileId = id, TenantId = TestData.Tenant, UploadedByAccountId = TestData.Account, FileName = name, ContentType = "application/pdf" }, "%PDF"u8.ToArray(), default);
        return id;
    }

    [Fact]
    public async Task ServesAFileTheRevisionListedEvenAfterALaterEditRemovedIt()
    {
        var removed = await Uploaded("cu.pdf");
        var article = TestData.Article(ArticleStatus.PUBLISHED, media: [new(ArticleMediaType.FILE, "cu.pdf", removed.ToString("D"))]);
        var revision = ArticleRevisionRules.Capture(article, TestData.Account, TestData.Now);
        store.AddRevision(revision);
        ArticleRules.Update(article, article.Title, null, article.Body, article.Visibility, [], TestData.Now.AddMinutes(1));
        requests.Returns(article);

        var file = await Read(article.ArticleId, revision.RevisionId, removed);

        Assert.Equal("cu.pdf", file.FileName);
        Assert.Single(requests.Calls);
    }

    [Fact]
    public async Task RefusesAFileTheRevisionDoesNotList()
    {
        var other = await Uploaded("khac.pdf");
        var article = TestData.Article(ArticleStatus.PUBLISHED);
        var revision = ArticleRevisionRules.Capture(article, TestData.Account, TestData.Now);
        store.AddRevision(revision);
        requests.Returns(article);

        await Assert.ThrowsAsync<NotFoundException>(() => Read(article.ArticleId, revision.RevisionId, other));
    }

    [Fact]
    public async Task RefusesAnUnknownRevision()
    {
        var article = TestData.Article(ArticleStatus.PUBLISHED);
        requests.Returns(article);

        await Assert.ThrowsAsync<NotFoundException>(() => Read(article.ArticleId, Guid.NewGuid(), Guid.NewGuid()));
    }
}
