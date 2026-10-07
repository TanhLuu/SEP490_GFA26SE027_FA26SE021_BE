using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class ContentPersistenceTests
{
    private static Article Draft(Guid tenant, ContentCategory? category = null) => Article.Create(tenant, Guid.NewGuid(),
        category, "Title", null, "Body", "PUBLIC", [], [], DateTimeOffset.UtcNow);

    [Fact]
    public void PostgreSqlModelHasSixTablesThreeInternalForeignKeysAndCanonicalColumns()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var entities = db.Model.GetEntityTypes().Where(e => e.ClrType.Namespace != "BizConnect.CommunityEvent.Domain.CheckIn").Where(e => e.ClrType.Namespace is not ("BizConnect.CommunityEvent.Domain.Surveys" or "BizConnect.CommunityEvent.Domain.Voting" or "BizConnect.CommunityEvent.Domain.Events")).ToArray();
        Assert.Equal(6, entities.Length);
        var fks = entities.SelectMany(e => e.GetForeignKeys()).ToArray();
        Assert.Equal(3, fks.Length);
        Assert.All(fks, fk => Assert.Contains(fk.PrincipalEntityType.ClrType, new[] { typeof(Article), typeof(ContentCategory) }));
        var article = db.Model.FindEntityType(typeof(Article))!;
        Assert.True(article.FindProperty("Version")!.IsConcurrencyToken);
        Assert.Equal("bigint", article.FindProperty("Version")!.GetColumnType());
        Assert.Equal("timestamp with time zone", article.FindProperty("PublishedAt")!.GetColumnType());
        Assert.Equal(DeleteBehavior.Restrict, Assert.Single(article.GetForeignKeys()).DeleteBehavior);
        Assert.Null(article.FindProperty("OrganizationUnitId"));
        var category = db.Model.FindEntityType(typeof(ContentCategory))!;
        Assert.Null(category.FindProperty("Version"));
        Assert.Null(category.FindProperty("UpdatedAt"));
        Assert.Contains(category.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "TenantId", "Name" }));
        var audience = db.Model.FindEntityType(typeof(ArticleAudience))!;
        Assert.Contains(audience.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "ArticleId", "AudienceType", "AudienceId" }));
        var assembly = db.GetService<IMigrationsAssembly>();
        Assert.Equal(2, assembly.Migrations.Count(x => !x.Key.EndsWith("_AddCommunitySurveys") && !x.Key.EndsWith("_AddCommunityVoting") && !x.Key.EndsWith("_AddCommunityEvents") && !x.Key.EndsWith("_AddCommunityEventCheckIn")));
        var migration = assembly.CreateMigration(assembly.Migrations.Single(x => x.Key.EndsWith("_AddCommunityContent")).Value, db.Database.ProviderName!);
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToArray();
        Assert.Equal(new[] { "article_audiences", "article_media", "articles", "content_categories" }, tables.Select(x => x.Name).Order().ToArray());
        Assert.Equal(3, tables.Sum(x => x.ForeignKeys.Count));
        Assert.All(migration.UpOperations, operation => Assert.True(operation is CreateTableOperation or CreateIndexOperation));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task DatabaseUniqueIndexesAreFinalGuards()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        await using (var db = host.NewDb())
        {
            db.Add(ContentCategory.Create(host.Tenant, "News", null, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
            db.Add(ContentCategory.Create(host.Tenant, "News", null, DateTimeOffset.UtcNow));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        await using (var db = host.NewDb())
        {
            var target = new AudienceTarget("ACCOUNT", host.Account);
            var article = Article.Create(host.Tenant, host.Account, null, "Title", null, "Body", "TARGETED", [target], [], DateTimeOffset.UtcNow);
            db.Add(article);
            await db.SaveChangesAsync();
            db.ArticleAudiences.Add(ArticleAudience.Create(article.ArticleId, target));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task RealEfConcurrencyRejectsSecondWriterAndRollsBackItsOutbox()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        await using (var seed = host.NewDb())
        {
            seed.Add(Draft(host.Tenant));
            await seed.SaveChangesAsync();
        }
        await using var first = host.NewDb();
        await using var second = host.NewDb();
        var winner = await first.Articles.SingleAsync();
        var loser = await second.Articles.SingleAsync();
        Assert.Equal(1, winner.Version);
        winner.Publish(DateTimeOffset.UtcNow);
        await first.SaveChangesAsync();
        loser.Publish(DateTimeOffset.UtcNow);
        second.OutboxMessages.Add(OutboxMessage.CreatePending(new MessageData(Guid.NewGuid(), "CommunityArticlePublished", 1, "{}", DateTimeOffset.UtcNow)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        await using var verify = host.NewDb();
        Assert.Equal(2, (await verify.Articles.SingleAsync()).Version);
        Assert.Empty(await verify.OutboxMessages.ToListAsync());
    }

    [Fact]
    public async Task ChildOnlyUpdateStillUsesAggregateVersionAndCategoryDeactivationRetainsHistory()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        Guid id;
        await using (var seed = host.NewDb())
        {
            var category = ContentCategory.Create(host.Tenant, "News", null, DateTimeOffset.UtcNow);
            var article = Draft(host.Tenant, category);
            seed.Add(article);
            await seed.SaveChangesAsync();
            category.Deactivate();
            await seed.SaveChangesAsync();
            Assert.Equal(category.CategoryId, article.CategoryId);
            id = article.ArticleId;
        }
        await using var db = host.NewDb();
        var repository = new ContentRepository(db);
        var stored = (await repository.FindArticleAsync(host.Tenant, id, default))!;
        repository.ExpectVersion(stored, stored.Version);
        stored.Update(stored.Category, stored.Title, stored.Summary, stored.Body, "PUBLIC", [],
            [new MediaMetadata("FILE", ObjectKey: "files/key")], stored.UpdatedAt);
        await db.SaveChangesAsync();
        Assert.Equal(2, stored.Version);
        Assert.NotNull(stored.CategoryId);
        Assert.Equal("INACTIVE", stored.Category!.Status);
        Assert.Single(await db.ArticleMedia.ToListAsync());
    }
}
