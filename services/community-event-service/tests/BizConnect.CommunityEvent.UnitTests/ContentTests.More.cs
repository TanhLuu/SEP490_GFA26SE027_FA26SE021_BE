using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

/// <summary>Additional FN-044/046 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class ContentTests
{
    // FN-044-03
    [Fact, UnitCase("FN-044-03", "UTCID06", "B", Pre = "Page range 1–10000", Input = "RevisionsAsync(page=10001)",
        Return = "No data", Exception = "ArgumentException: Invalid page")]
    public async Task FN044_03_UTCID06_PageTooLarge()
        => await Assert.ThrowsAsync<ArgumentException>(() => Workspace(TestActor.Admin(_tenant)).RevisionsAsync(_tenant, Stored().ArticleId, 10001, default));

    [Fact, UnitCase("FN-044-03", "UTCID07", "N", Pre = "Article with one captured revision (version 2)", Input = "RevisionAsync(revisionId)",
        Return = "Revision version 2 with the article snapshot")]
    public async Task FN044_03_UTCID07_ViewRevision()
    {
        var article = Stored();
        _store.Capture(article, Guid.NewGuid(), T0.AddHours(-1));
        var view = await Workspace(TestActor.Admin(_tenant)).RevisionAsync(_tenant, article.ArticleId, _store.Revisions.Single().RevisionId, default);
        Assert.Equal(2, view.Version);
    }

    [Fact, UnitCase("FN-044-03", "UTCID08", "B", Pre = "Article never read", Input = "StatisticsAsync",
        Return = "UniqueReaders = 0; LastReadAt = null")]
    public async Task FN044_03_UTCID08_NoReads()
    {
        var stats = await Workspace(TestActor.Admin(_tenant)).StatisticsAsync(_tenant, Stored().ArticleId, default);
        Assert.Equal(0, stats.UniqueReaders);
        Assert.Null(stats.LastReadAt);
    }

    [Fact, UnitCase("FN-044-03", "UTCID09", "A", Pre = "Article id unknown in tenant", Input = "RevisionsAsync(page=1)",
        Return = "No data", Exception = "NotFoundException")]
    public async Task FN044_03_UTCID09_UnknownArticle()
        => await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Admin(_tenant)).RevisionsAsync(_tenant, Guid.NewGuid(), 1, default));

    // FN-045-01
    [Fact, UnitCase("FN-045-01", "UTCID08", "A", Pre = "Consumer news list", Input = "publishedFrom later than publishedTo",
        Return = "No data", Exception = "ArgumentException: Invalid content filter")]
    public void FN045_01_UTCID08_InvertedDateRange()
        => Assert.Throws<ArgumentException>(() => new ContentQuery { PublishedFrom = T0, PublishedTo = T0.AddDays(-1) }.Validate(consumer: true));

    [Fact, UnitCase("FN-045-01", "UTCID09", "A", Pre = "PUBLIC article still DRAFT", Input = "anonymous visitor opens article",
        Return = "No data", Exception = "NotFoundException")]
    public async Task FN045_01_UTCID09_AnonymousDraft()
        => await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Anonymous(_tenant)).ReadableAsync(_tenant, Stored(published: false).ArticleId, false, true, default));

    // FN-045-02
    [Fact, UnitCase("FN-045-02", "UTCID06", "A", Pre = "MEMBERS_ONLY article with FILE agenda.pdf", Input = "anonymous visitor downloads it",
        Return = "No file", Exception = "NotFoundException")]
    public async Task FN045_02_UTCID06_AnonymousMembersOnlyFile()
    {
        var fileId = Guid.NewGuid();
        _store.Files[fileId] = (new ArticleFile { FileId = fileId, TenantId = _tenant, FileName = "agenda.pdf", ContentType = "application/pdf" }, "%PDF"u8.ToArray());
        var article = Stored(ContentVisibility.MEMBERS_ONLY, media: [new MediaMetadata(ArticleMediaType.FILE, "agenda.pdf", fileId.ToString("D"))]);
        await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Anonymous(_tenant)).DownloadAsync(_tenant, article.ArticleId, fileId, false, true, default));
    }

    [Fact, UnitCase("FN-045-02", "UTCID07", "N", Pre = "MEMBERS_ONLY article; owner has active membership", Input = "ReadAsync",
        Return = "Read row recorded at T0")]
    public async Task FN045_02_UTCID07_MemberRead()
    {
        var article = Stored(ContentVisibility.MEMBERS_ONLY);
        await Workspace(TestActor.Owner(_tenant)).ReadAsync(_tenant, article.ArticleId, default);
        Assert.Equal(T0, Assert.Single(_store.Reads).FirstReadAt);
    }

    [Fact, UnitCase("FN-045-02", "UTCID08", "A", Pre = "Article id unknown", Input = "ReadAsync by business owner",
        Return = "No read recorded", Exception = "NotFoundException")]
    public async Task FN045_02_UTCID08_UnknownArticle()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Owner(_tenant)).ReadAsync(_tenant, Guid.NewGuid(), default));
        Assert.Empty(_store.Reads);
    }

    [Fact, UnitCase("FN-045-02", "UTCID09", "A", Pre = "Attachment stored under another tenant", Input = "DownloadAsync(fileId)",
        Return = "No file", Exception = "NotFoundException")]
    public async Task FN045_02_UTCID09_FileOfOtherTenant()
    {
        var fileId = Guid.NewGuid();
        _store.Files[fileId] = (new ArticleFile { FileId = fileId, TenantId = Guid.NewGuid(), FileName = "agenda.pdf", ContentType = "application/pdf" }, "%PDF"u8.ToArray());
        var article = Stored(media: [new MediaMetadata(ArticleMediaType.FILE, "agenda.pdf", fileId.ToString("D"))]);
        await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Anonymous(_tenant)).DownloadAsync(_tenant, article.ArticleId, fileId, false, true, default));
    }
}
