using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using Microsoft.Extensions.DependencyInjection;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.RecordArticleRead;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.RestoreArticle;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.UploadArticleFile;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.DownloadArticleFile;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevision;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleRevisions;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticleStatistics;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;
/// <summary>FN-043 news management and FN-044 member news reading.</summary>
public sealed partial class ContentTests
{
    private static readonly DateTimeOffset T0 = Time.T0;
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly ArticleStore _store = new();
    private readonly NoUnit _unit = new();
    /// <summary>Sends each article workspace request to its MediatR handler, as the controllers do.</summary>
    private sealed class WorkspaceHandlers(ArticleStore store, NoUnit unit, TestActor actor, bool member)
    {
        private readonly MediatR.ISender _sender = BuildSender(store, unit, actor, member);
        private static MediatR.ISender BuildSender(ArticleStore store, NoUnit unit, TestActor actor, bool member)
        {
            var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
            services.AddSingleton<ICurrentActor>(actor);
            services.AddSingleton<ICommunityAccessAuthorizer>(new CommunityAccessAuthorizer(actor));
            services.AddSingleton<IContentMembershipBoundary>(new Membership(member));
            services.AddSingleton<TimeProvider>(new FixedTime(T0));
            services.AddSingleton<BizConnect.CommunityEvent.Application.IntegrationEvents.ICommunityUnitOfWork>(unit);
            services.AddSingleton<IContentStore>(store);
            services.AddSingleton<IArticleFileStore>(store);
            services.AddSingleton<IArticleRevisionStore>(store);
            services.AddSingleton<IArticleReadStore>(store);
            services.AddSingleton<IArticleUploadMaintenanceStore>(store);
            services.AddSingleton<ICommunityPackagePolicy>(new AllowPackages());
            BizConnect.CommunityEvent.Application.DependencyInjection.AddApplication(services);
            return services.BuildServiceProvider().GetRequiredService<MediatR.ISender>();
        }

        private sealed class AllowPackages : ICommunityPackagePolicy
        {
            public Task RequireAsync(Guid tenant, string code, CancellationToken ct) => Task.CompletedTask;
            public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => Task.CompletedTask;
        }

        public Task<Article> ReadableAsync(Guid tenant, Guid id, bool management, bool anonymous, CancellationToken ct) => _sender.Send(new BizConnect.CommunityEvent.Application.Features.Content.Queries.ReadArticle.ReadArticleQuery(tenant, id, management, anonymous), ct);
        public Task<ArticleFileView> UploadAsync(Guid tenant, string name, string mediaType, byte[] bytes, CancellationToken ct) => _sender.Send(new UploadArticleFileCommand(tenant, name, mediaType, bytes), ct);
        public Task<ArticleFileDownload> DownloadAsync(Guid tenant, Guid id, Guid file, bool management, bool anonymous, CancellationToken ct) => _sender.Send(new DownloadArticleFileQuery(tenant, id, file, management, anonymous), ct);
        public Task<ArticleResponse> RestoreAsync(Guid tenant, Guid id, long version, CancellationToken ct) => _sender.Send(new RestoreArticleCommand(tenant, id, version), ct);
        public Task<IReadOnlyList<ArticleRevisionSummary>> RevisionsAsync(Guid tenant, Guid id, int page, CancellationToken ct) => _sender.Send(new GetArticleRevisionsQuery(tenant, id, page), ct);
        public Task<ArticleRevisionView> RevisionAsync(Guid tenant, Guid id, Guid revision, CancellationToken ct) => _sender.Send(new GetArticleRevisionQuery(tenant, id, revision), ct);
        public Task<ArticleStatistics> StatisticsAsync(Guid tenant, Guid id, CancellationToken ct) => _sender.Send(new GetArticleStatisticsQuery(tenant, id), ct);
        public Task ReadAsync(Guid tenant, Guid id, CancellationToken ct) => _sender.Send(new RecordArticleReadCommand(tenant, id), ct);
    }

    private WorkspaceHandlers Workspace(TestActor actor, bool member = true) => new(_store, _unit, actor, member);
    private Article Stored(ContentVisibility visibility = ContentVisibility.PUBLIC, bool published = true, IReadOnlyCollection<MediaMetadata>? media = null)
    {
        var article = Build.Article(_tenant, visibility, published, media);
        _store.Add(article);
        return article;
    }

    // FN-043-01 Compose news and attach media
    [Fact, UnitCase("FN-043-01", "UTCID01", "N", Pre = "Association admin of tenant T1", Input = "title='Annual meeting notice'; visibility=MEMBERS_ONLY; no media", Return = "Article in DRAFT, PublishedAt null")]
    public void FN043_01_UTCID01_CreateDraft()
    {
        var article = ArticleRules.Create(_tenant, Guid.NewGuid(), "Annual meeting notice", "Summary", "Agenda", ContentVisibility.MEMBERS_ONLY, [], T0);
        Assert.Equal(ArticleStatus.DRAFT, article.Status);
        Assert.Null(article.PublishedAt);
    }

    [Fact, UnitCase("FN-043-01", "UTCID02", "A", Pre = "Association admin of tenant T1", Input = "title='   ' (blank)", Return = "No article created", Exception = "InputValidationException")]
    public void FN043_01_UTCID02_BlankTitle() => Assert.Throws<InputValidationException>(() => ArticleRules.Create(_tenant, Guid.NewGuid(), "   ", null, "Body", ContentVisibility.PUBLIC, [], T0));
    [Fact, UnitCase("FN-043-01", "UTCID03", "B", Pre = "Association admin of tenant T1", Input = "title length = 300 characters", Return = "Article created with 300-character title")]
    public void FN043_01_UTCID03_Title300() => Assert.Equal(300, ArticleRules.Create(_tenant, Guid.NewGuid(), new string ('A', 300), null, "Body", ContentVisibility.PUBLIC, [], T0).Title.Length);
    [Fact, UnitCase("FN-043-01", "UTCID04", "B", Pre = "Association admin of tenant T1", Input = "title length = 301 characters", Return = "No article created", Exception = "InputValidationException")]
    public void FN043_01_UTCID04_Title301() => Assert.Throws<InputValidationException>(() => ArticleRules.Create(_tenant, Guid.NewGuid(), new string ('A', 301), null, "Body", ContentVisibility.PUBLIC, [], T0));
    [Fact, UnitCase("FN-043-01", "UTCID05", "N", Pre = "Association admin of tenant T1", Input = "media VIDEO_LINK https://video.bizconnect.vn/intro", Return = "Article has 1 VIDEO_LINK media")]
    public void FN043_01_UTCID05_VideoLink()
    {
        var article = ArticleRules.Create(_tenant, Guid.NewGuid(), "Intro", null, "Body", ContentVisibility.PUBLIC, [new MediaMetadata(ArticleMediaType.VIDEO_LINK, ExternalUrl: "https://video.bizconnect.vn/intro")], T0);
        Assert.Equal(ArticleMediaType.VIDEO_LINK, Assert.Single(article.Media).MediaType);
    }

    [Fact, UnitCase("FN-043-01", "UTCID06", "A", Pre = "Association admin of tenant T1", Input = "media IMAGE objectKey='../secret.png'", Return = "No article created", Exception = "ArgumentException: Invalid object storage reference")]
    public void FN043_01_UTCID06_TraversalKey() => Assert.Throws<ArgumentException>(() => ArticleRules.Create(_tenant, Guid.NewGuid(), "Intro", null, "Body", ContentVisibility.PUBLIC, [new MediaMetadata(ArticleMediaType.IMAGE, "secret.png", "../secret.png")], T0));
    [Fact, UnitCase("FN-043-01", "UTCID07", "N", Pre = "Association admin of tenant T1; no pending uploads", Input = "upload banner.png (image/png, 64x64)", Return = "File view with media type IMAGE; file stored; 1 save")]
    public async Task FN043_01_UTCID07_UploadPng()
    {
        var view = await Workspace(TestActor.Admin(_tenant)).UploadAsync(_tenant, "banner.png", "image/png", Build.Png(), default);
        Assert.Equal(ArticleMediaType.IMAGE, view.MediaType);
        Assert.Single(_store.Files);
        Assert.Equal(1, _unit.Saves);
    }

    [Fact, UnitCase("FN-043-01", "UTCID08", "A", Pre = "Association admin of tenant T1", Input = "upload report.png declared image/png but content is %PDF", Return = "No file stored", Exception = "ArgumentException: Supported files ...")]
    public async Task FN043_01_UTCID08_SpoofedFile()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Workspace(TestActor.Admin(_tenant)).UploadAsync(_tenant, "report.png", "image/png", "%PDF-1.7 fake"u8.ToArray(), default));
        Assert.Empty(_store.Files);
    }

    [Fact, UnitCase("FN-043-01", "UTCID09", "A", Pre = "Business owner (no content permission) of tenant T1", Input = "upload banner.png", Return = "No file stored", Exception = "ForbiddenException")]
    public async Task FN043_01_UTCID09_OwnerCannotUpload() => await Assert.ThrowsAsync<ForbiddenException>(() => Workspace(TestActor.Owner(_tenant)).UploadAsync(_tenant, "banner.png", "image/png", Build.Png(), default));
    // FN-043-02 Publish, archive and restore news
    [Fact, UnitCase("FN-043-02", "UTCID01", "N", Pre = "Article in DRAFT created at T0", Input = "publish at T0+5m", Return = "Status PUBLISHED; PublishedAt set")]
    public void FN043_02_UTCID01_Publish()
    {
        var article = ArticleRules.Create(_tenant, Guid.NewGuid(), "Title", null, "Body", ContentVisibility.PUBLIC, [], T0);
        ArticleRules.Publish(article, T0.AddMinutes(5));
        Assert.Equal(ArticleStatus.PUBLISHED, article.Status);
        Assert.NotNull(article.PublishedAt);
    }

    [Fact, UnitCase("FN-043-02", "UTCID02", "N", Pre = "Article PUBLISHED", Input = "archive at T0+10m", Return = "Status ARCHIVED")]
    public void FN043_02_UTCID02_Archive()
    {
        var article = Build.Article(_tenant);
        ArticleRules.Archive(article, T0.AddMinutes(10));
        Assert.Equal(ArticleStatus.ARCHIVED, article.Status);
    }

    [Fact, UnitCase("FN-043-02", "UTCID03", "N", Pre = "Article ARCHIVED; stored version 2", Input = "RestoreAsync(version=2) by association admin", Return = "Status PUBLISHED; 1 revision captured; 1 save")]
    public async Task FN043_02_UTCID03_Restore()
    {
        var article = Stored();
        ArticleRules.Archive(article, T0.AddMinutes(-30));
        var result = await Workspace(TestActor.Admin(_tenant)).RestoreAsync(_tenant, article.ArticleId, 2, default);
        Assert.Equal(ArticleStatus.PUBLISHED, result.Status);
        Assert.Single(_store.Revisions);
        Assert.Equal(1, _unit.Saves);
    }

    [Fact, UnitCase("FN-043-02", "UTCID04", "A", Pre = "Article still DRAFT", Input = "archive", Return = "Status stays DRAFT", Exception = "ContentStateException")]
    public void FN043_02_UTCID04_ArchiveDraft()
    {
        var article = Build.Article(_tenant, published: false);
        Assert.Throws<ContentStateException>(() => ArticleRules.Archive(article, T0));
        Assert.Equal(ArticleStatus.DRAFT, article.Status);
    }

    [Fact, UnitCase("FN-043-02", "UTCID05", "B", Pre = "Article DRAFT created at T0", Input = "publish at T0-1m (before creation)", Return = "Not published", Exception = "ArgumentException")]
    public void FN043_02_UTCID05_PublishBeforeCreation()
    {
        var article = ArticleRules.Create(_tenant, Guid.NewGuid(), "Title", null, "Body", ContentVisibility.PUBLIC, [], T0);
        Assert.Throws<ArgumentException>(() => ArticleRules.Publish(article, T0.AddMinutes(-1)));
    }

    [Fact, UnitCase("FN-043-02", "UTCID06", "A", Pre = "Article ARCHIVED; stored version 2", Input = "RestoreAsync(version=1) (stale)", Return = "No change; no save", Exception = "ContentStateException")]
    public async Task FN043_02_UTCID06_StaleVersion()
    {
        var article = Stored();
        ArticleRules.Archive(article, T0.AddMinutes(-30));
        await Assert.ThrowsAsync<ContentStateException>(() => Workspace(TestActor.Admin(_tenant)).RestoreAsync(_tenant, article.ArticleId, 1, default));
        Assert.Equal(0, _unit.Saves);
    }

    [Fact, UnitCase("FN-043-02", "UTCID07", "A", Pre = "Article PUBLISHED", Input = "restore (not archived)", Return = "Status stays PUBLISHED", Exception = "ContentStateException")]
    public void FN043_02_UTCID07_RestorePublished() => Assert.Throws<ContentStateException>(() => ArticleRules.Restore(Build.Article(_tenant), T0));
    // FN-043-03 View versions and read statistics
    [Fact, UnitCase("FN-043-03", "UTCID01", "N", Pre = "Article with 2 captured revisions", Input = "RevisionsAsync(page=1) by association admin", Return = "2 revision summaries, newest first")]
    public async Task FN043_03_UTCID01_ListRevisions()
    {
        var article = Stored();
        _store.Capture(article, Guid.NewGuid(), T0.AddHours(-2));
        typeof(Article).GetProperty(nameof(Article.Version))!.SetValue(article, 3L);
        _store.Capture(article, Guid.NewGuid(), T0.AddHours(-1));
        var list = await Workspace(TestActor.Admin(_tenant)).RevisionsAsync(_tenant, article.ArticleId, 1, default);
        Assert.Equal([3L, 2L], list.Select(r => r.Version));
    }

    [Fact, UnitCase("FN-043-03", "UTCID02", "B", Pre = "Article exists", Input = "RevisionsAsync(page=0)", Return = "No data", Exception = "ArgumentException: Invalid page")]
    public async Task FN043_03_UTCID02_PageZero() => await Assert.ThrowsAsync<ArgumentException>(() => Workspace(TestActor.Admin(_tenant)).RevisionsAsync(_tenant, Stored().ArticleId, 0, default));
    [Fact, UnitCase("FN-043-03", "UTCID03", "A", Pre = "Article exists without the requested revision", Input = "RevisionAsync(random revisionId)", Return = "No data", Exception = "NotFoundException")]
    public async Task FN043_03_UTCID03_RevisionMissing() => await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Admin(_tenant)).RevisionAsync(_tenant, Stored().ArticleId, Guid.NewGuid(), default));
    [Fact, UnitCase("FN-043-03", "UTCID04", "N", Pre = "Reader A read twice, reader B once", Input = "StatisticsAsync by association admin", Return = "UniqueReaders = 2; LastReadAt = latest read")]
    public async Task FN043_03_UTCID04_Statistics()
    {
        var article = Stored();
        var a = Guid.NewGuid();
        await _store.RecordReadAsync(article.ArticleId, a, T0.AddMinutes(-20), default);
        await _store.RecordReadAsync(article.ArticleId, Guid.NewGuid(), T0.AddMinutes(-10), default);
        await _store.RecordReadAsync(article.ArticleId, a, T0.AddMinutes(-5), default);
        var stats = await Workspace(TestActor.Admin(_tenant)).StatisticsAsync(_tenant, article.ArticleId, default);
        Assert.Equal(2, stats.UniqueReaders);
        Assert.Equal(T0.AddMinutes(-5), stats.LastReadAt);
    }

    [Fact, UnitCase("FN-043-03", "UTCID05", "A", Pre = "Business owner of tenant T1", Input = "StatisticsAsync", Return = "No data", Exception = "ForbiddenException")]
    public async Task FN043_03_UTCID05_OwnerForbidden() => await Assert.ThrowsAsync<ForbiddenException>(() => Workspace(TestActor.Owner(_tenant)).StatisticsAsync(_tenant, Stored().ArticleId, default));
    // FN-044-01 List and view news details
    [Fact, UnitCase("FN-044-01", "UTCID01", "N", Pre = "PUBLIC article PUBLISHED", Input = "anonymous visitor opens article", Return = "Article returned")]
    public async Task FN044_01_UTCID01_AnonymousPublic()
    {
        var article = Stored();
        Assert.Same(article, await Workspace(TestActor.Anonymous(_tenant)).ReadableAsync(_tenant, article.ArticleId, false, true, default));
    }

    [Fact, UnitCase("FN-044-01", "UTCID02", "A", Pre = "MEMBERS_ONLY article PUBLISHED", Input = "anonymous visitor opens article", Return = "No data", Exception = "NotFoundException")]
    public async Task FN044_01_UTCID02_AnonymousMembersOnly() => await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Anonymous(_tenant)).ReadableAsync(_tenant, Stored(ContentVisibility.MEMBERS_ONLY).ArticleId, false, true, default));
    [Fact, UnitCase("FN-044-01", "UTCID03", "N", Pre = "MEMBERS_ONLY article PUBLISHED; owner has active membership", Input = "business owner opens article", Return = "Article returned")]
    public async Task FN044_01_UTCID03_MemberReads()
    {
        var article = Stored(ContentVisibility.MEMBERS_ONLY);
        Assert.Same(article, await Workspace(TestActor.Owner(_tenant)).ReadableAsync(_tenant, article.ArticleId, false, false, default));
    }

    [Fact, UnitCase("FN-044-01", "UTCID04", "A", Pre = "MEMBERS_ONLY article PUBLISHED; owner has no active membership", Input = "business owner opens article", Return = "No data", Exception = "NotFoundException")]
    public async Task FN044_01_UTCID04_NonMember() => await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Owner(_tenant), member: false).ReadableAsync(_tenant, Stored(ContentVisibility.MEMBERS_ONLY).ArticleId, false, false, default));
    [Fact, UnitCase("FN-044-01", "UTCID05", "A", Pre = "Consumer news list", Input = "filter status=DRAFT", Return = "No data", Exception = "ArgumentException: Invalid content filter")]
    public void FN044_01_UTCID05_ConsumerDraftFilter() => Assert.Throws<ArgumentException>(() => new ContentQuery { Status = "DRAFT" }.Validate(consumer: true));
    [Fact, UnitCase("FN-044-01", "UTCID06", "B", Pre = "Consumer news list", Input = "search length = 200; page=1; size=20", Return = "PageRequest(1, 20)")]
    public void FN044_01_UTCID06_Search200() => Assert.Equal(new PageRequest(1, 20), new ContentQuery { Search = new string ('a', 200) }.Validate(consumer: true));
    [Fact, UnitCase("FN-044-01", "UTCID07", "B", Pre = "Consumer news list", Input = "search length = 201", Return = "No data", Exception = "ArgumentException: Invalid content filter")]
    public void FN044_01_UTCID07_Search201() => Assert.Throws<ArgumentException>(() => new ContentQuery { Search = new string ('a', 201) }.Validate(consumer: true));
    // FN-044-02 Download attachments and record reads
    [Fact, UnitCase("FN-044-02", "UTCID01", "N", Pre = "PUBLIC article PUBLISHED; business owner signed in", Input = "ReadAsync twice by the same account", Return = "1 read row; LastReadAt = T0")]
    public async Task FN044_02_UTCID01_RecordRead()
    {
        var article = Stored();
        var service = Workspace(TestActor.Owner(_tenant));
        await service.ReadAsync(_tenant, article.ArticleId, default);
        await service.ReadAsync(_tenant, article.ArticleId, default);
        Assert.Equal(T0, Assert.Single(_store.Reads).LastReadAt);
    }

    [Fact, UnitCase("FN-044-02", "UTCID02", "N", Pre = "Article has FILE media agenda.pdf stored in workspace", Input = "DownloadAsync(fileId) by anonymous visitor", Return = "agenda.pdf content (application/pdf)")]
    public async Task FN044_02_UTCID02_Download()
    {
        var fileId = Guid.NewGuid();
        _store.Files[fileId] = (new ArticleFile { FileId = fileId, TenantId = _tenant, FileName = "agenda.pdf", ContentType = "application/pdf" }, "%PDF"u8.ToArray());
        var article = Stored(media: [new MediaMetadata(ArticleMediaType.FILE, "agenda.pdf", fileId.ToString("D"))]);
        var file = await Workspace(TestActor.Anonymous(_tenant)).DownloadAsync(_tenant, article.ArticleId, fileId, false, true, default);
        Assert.Equal("agenda.pdf", file.FileName);
    }

    [Fact, UnitCase("FN-044-02", "UTCID03", "A", Pre = "Article has no attachment with the requested id", Input = "DownloadAsync(random fileId)", Return = "No data", Exception = "NotFoundException")]
    public async Task FN044_02_UTCID03_FileNotAttached() => await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Anonymous(_tenant)).DownloadAsync(_tenant, Stored().ArticleId, Guid.NewGuid(), false, true, default));
    [Fact, UnitCase("FN-044-02", "UTCID04", "A", Pre = "Visitor not signed in", Input = "ReadAsync", Return = "No read recorded", Exception = "UnauthenticatedException")]
    public async Task FN044_02_UTCID04_Unauthenticated()
    {
        await Assert.ThrowsAsync<UnauthenticatedException>(() => Workspace(TestActor.Anonymous(_tenant)).ReadAsync(_tenant, Stored().ArticleId, default));
        Assert.Empty(_store.Reads);
    }

    [Fact, UnitCase("FN-044-02", "UTCID05", "A", Pre = "Article still DRAFT", Input = "ReadAsync by business owner", Return = "No read recorded", Exception = "NotFoundException")]
    public async Task FN044_02_UTCID05_DraftHidden()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Workspace(TestActor.Owner(_tenant)).ReadAsync(_tenant, Stored(published: false).ArticleId, default));
        Assert.Empty(_store.Reads);
    }
}
