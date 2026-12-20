using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using BizConnect.CommunityEvent.IntegrationTests.Common;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Storage;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Features.Content;

public sealed class ArticleStoreTests(PostgreSqlFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task MembersSeeTheNewestPublicationFirstWhileManagersKeepCreationOrder()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        // Prepared a month ago, published today.
        var waited = Published(db, tenant, "Prepared early", now.AddDays(-30), now.AddHours(-1));
        var middle = Published(db, tenant, "Middle", now.AddDays(-15), now.AddDays(-15));
        var recent = Published(db, tenant, "Recent", now.AddDays(-2), now.AddDays(-2));
        await db.SaveChangesAsync();
        var store = new ContentStore(db);

        var member = await store.ArticlesAsync(tenant, new ContentQuery(), new PageRequest(), Reader(tenant), default);
        var manager = await store.ArticlesAsync(tenant, new ContentQuery(), new PageRequest(), null, default);

        Assert.Equal([waited, recent, middle], member.Items.Select(x => x.ArticleId));
        Assert.Equal([recent, middle, waited], manager.Items.Select(x => x.ArticleId));
    }

    [Theory]
    [InlineData("hoa binh")]
    [InlineData("HÒA   bình")]
    [InlineData("hòa\u00a0bình")]
    [InlineData("hoabinh")]
    public async Task SearchIgnoresAccentsCaseAndSpaces(string term)
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var match = Published(db, tenant, "Hội nghị Hòa Bình", now.AddDays(-3), now.AddDays(-3));
        Published(db, tenant, "Hội chợ Hà Nội", now.AddDays(-2), now.AddDays(-2));
        await db.SaveChangesAsync();

        var found = await new ContentStore(db).ArticlesAsync(tenant, new ContentQuery { Search = term }, new PageRequest(), Reader(tenant), default);

        Assert.Equal(1, found.TotalCount);
        Assert.Equal(match, Assert.Single(found.Items).ArticleId);
    }

    [Fact]
    public async Task SearchMapsTheVietnameseDToD()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var match = Published(db, tenant, "Đại hội thường niên", now.AddDays(-3), now.AddDays(-3));
        await db.SaveChangesAsync();

        var found = await new ContentStore(db).ArticlesAsync(tenant, new ContentQuery { Search = "dai hoi" }, new PageRequest(), null, default);

        Assert.Equal(match, Assert.Single(found.Items).ArticleId);
    }

    [Fact]
    public async Task CleanupReclaimsFilesNothingCanShowAndKeepsAttachedOrHistoricFiles()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var old = now.AddDays(-3);
        var attached = File(db, tenant, old, retained: true);
        var attachedUpper = File(db, tenant, old, retained: true);
        var historic = File(db, tenant, old, retained: true);
        var ofDeletedArticle = File(db, tenant, old, retained: true);
        var neverAttached = File(db, tenant, old, retained: false);
        var recentOrphan = File(db, tenant, now.AddHours(-2), retained: true);

        // The edit removed `historic` from the article; the revision captured before it still lists the file.
        var article = ArticleRules.Create(tenant, Guid.NewGuid(), "Có tệp", null, "Body", ContentVisibility.PUBLIC,
            [Media(attached), Media(historic)], old);
        var revision = ArticleRevisionRules.Capture(article, Guid.NewGuid(), old.AddHours(1));
        ArticleRules.Update(article, "Có tệp", null, "Body", ContentVisibility.PUBLIC,
            [Media(attached), new MediaMetadata(ArticleMediaType.FILE, "upper.pdf", attachedUpper.FileId.ToString("D").ToUpperInvariant())], old.AddHours(1));
        db.Articles.Add(article);
        db.ArticleRevisions.Add(revision);
        await db.SaveChangesAsync();
        var storage = new RecordingStorage();

        var removed = await new ArticleWorkspaceStore(db, storage).CleanupFilesAsync(now.AddDays(-1), default);

        Assert.Equal(2, removed);
        Assert.Equal(new[] { ofDeletedArticle.ObjectKey, neverAttached.ObjectKey }.Order(), storage.Deleted.Order());
        var left = await db.ArticleFiles.AsNoTracking().Select(x => x.FileId).ToListAsync();
        Assert.Equal(new[] { attached.FileId, attachedUpper.FileId, historic.FileId, recentOrphan.FileId }.Order(), left.Order());
    }

    [Fact]
    public async Task RevisionPagesCarryTheTotalSoAFullLastPageHasNoEmptyNextPage()
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        var now = Factory.Clock.GetUtcNow();
        var article = Published(db, tenant, "Nhiều lần sửa", now.AddDays(-5), now.AddDays(-5));
        for (var version = 1; version <= 21; version++)
            db.ArticleRevisions.Add(new ArticleRevision { RevisionId = Guid.NewGuid(), ArticleId = article, Version = version, EditedByAccountId = Guid.NewGuid(), Snapshot = "{}", SavedAt = now.AddHours(-version) });
        await db.SaveChangesAsync();
        var store = new ArticleWorkspaceStore(db, new RecordingStorage());

        var first = await store.RevisionsAsync(article, 1, default);
        var second = await store.RevisionsAsync(article, 2, default);

        Assert.Equal((21L, 20, 21L), (first.TotalCount, first.Items.Count, first.Items[0].Version));
        Assert.Equal((21L, 1L), (second.TotalCount, Assert.Single(second.Items).Version));
    }

    private static ContentReaderContext Reader(Guid tenant) => new(tenant, Guid.NewGuid(), Guid.NewGuid(), true, true, []);

    private static Guid Published(CommunityEventDbContext db, Guid tenant, string title, DateTimeOffset created, DateTimeOffset published)
    {
        var article = new Article
        {
            ArticleId = Guid.NewGuid(), TenantId = tenant, Title = title, Body = "Body", Status = ArticleStatus.PUBLISHED,
            Visibility = ContentVisibility.PUBLIC, AuthorAccountId = Guid.NewGuid(), CreatedAt = created, UpdatedAt = published, PublishedAt = published
        };
        db.Articles.Add(article);
        return article.ArticleId;
    }

    private static ArticleFile File(CommunityEventDbContext db, Guid tenant, DateTimeOffset created, bool retained)
    {
        var id = Guid.NewGuid();
        var file = new ArticleFile
        {
            FileId = id, TenantId = tenant, UploadedByAccountId = Guid.NewGuid(), FileName = $"{id:N}.pdf", ContentType = "application/pdf",
            ObjectKey = $"article/{id:N}", ChecksumSha256 = new string('a', 64), Size = 4, CreatedAt = created, Retained = retained
        };
        db.ArticleFiles.Add(file);
        return file;
    }

    private static MediaMetadata Media(ArticleFile file) => new(ArticleMediaType.FILE, file.FileName, file.FileId.ToString("D"));

    private sealed class RecordingStorage : IPrivateFileStorage
    {
        public List<string> Deleted { get; } = [];
        public Task<StoredPrivateFile> PutAsync(string kind, Guid owner, Guid file, byte[] bytes, CancellationToken ct) => throw new NotSupportedException();
        public Task<byte[]> ReadAsync(string kind, Guid owner, string key, string checksum, int size, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteAsync(string kind, Guid owner, string key, CancellationToken ct)
        {
            Deleted.Add(key);
            return Task.CompletedTask;
        }
    }
}
