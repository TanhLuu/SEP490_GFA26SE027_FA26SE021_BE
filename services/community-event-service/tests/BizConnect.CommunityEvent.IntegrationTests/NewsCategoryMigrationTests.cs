using BizConnect.CommunityEvent.Domain;
using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

[Collection("PostgreSQL")]
[Trait("Category", "PostgreSQL")]
public sealed class NewsCategoryMigrationTests(PostgresFixture fixture)
{
    [PostgresFact]
    public async Task Upgrade_existing_association_preserves_articles_files_readers_and_legacy_revisions()
    {
        var tenant = Guid.NewGuid();
        var schema = TenantSchemaNames.For(tenant);
        var connection = new NpgsqlConnectionStringBuilder(fixture.Connection) { SearchPath = schema }.ConnectionString;
        await using var db = new CommunityEventDbContext(TenantSchemaProvisioner.Options<CommunityEventDbContext>(connection, schema));
        await fixture.Query($"CREATE SCHEMA {TenantSchemaNames.Quote(schema)}");
        var migrator = db.GetService<IMigrator>();
        var previous = db.Database.GetMigrations().TakeWhile(m=>!m.EndsWith("_RemoveNewsCategories")).Last();
        await migrator.MigrateAsync(previous);

        var article = Guid.NewGuid();
        var category = Guid.NewGuid();
        var account = Guid.NewGuid();
        var file = Guid.NewGuid();
        var revision = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var oldContent = new ArticleResponse(article, tenant, "Old title", "Summary", "Old body", ArticleStatus.PUBLISHED, ContentVisibility.PUBLIC,
            [], account, now, now, now, 1);
        var legacy = JsonSerializer.SerializeToNode(oldContent)!.AsObject();
        legacy["Category"] = JsonSerializer.SerializeToNode(new { CategoryId = category, TenantId = tenant, Name = "Old category" });
        var snapshot = legacy.ToJsonString();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO content_categories (category_id, tenant_id, name, status, created_at)
                VALUES ({category}, {tenant}, 'Old category', 'ACTIVE', {now});
            INSERT INTO articles (article_id, tenant_id, category_id, title, summary, body, status, visibility,
                author_account_id, published_at, created_at, updated_at, version, body_format, cover_object_key)
                VALUES ({article}, {tenant}, {category}, 'Keep title', 'Summary', 'Keep body', 'PUBLISHED', 'PUBLIC',
                    {account}, {now}, {now}, {now}, 2, 'MARKDOWN', {file.ToString()});
            INSERT INTO article_files (file_id, tenant_id, uploaded_by_account_id, file_name, content_type, content, created_at, retained)
                VALUES ({file}, {tenant}, {account}, 'cover.png', 'image/png', {new byte[] { 1, 2, 3, 4 }}, {now}, true);
            INSERT INTO article_media (article_media_id, article_id, media_type, file_name, object_key, sort_order)
                VALUES ({Guid.NewGuid()}, {article}, 'IMAGE', 'cover.png', {file.ToString()}, 0);
            INSERT INTO article_reads (article_id, account_id, first_read_at, last_read_at)
                VALUES ({article}, {account}, {now}, {now});
            INSERT INTO article_revisions (revision_id, article_id, version, edited_by_account_id, snapshot, saved_at)
                VALUES ({revision}, {article}, 1, {account}, {snapshot}::jsonb, {now});
            """);

        await using var data = NpgsqlDataSource.Create(fixture.Connection);
        var registry = new TenantSchemaRegistry(data, TimeProvider.System, "public.community_tenant_schemas");
        var provisioner = new TenantSchemaProvisioner(fixture.Connection, registry,
            (c, s) => new CommunityEventDbContext(TenantSchemaProvisioner.Options<CommunityEventDbContext>(c, s)), "community-tenant-schema");
        var removeCategory=db.Database.GetMigrations().Single(m=>m.EndsWith("_RemoveNewsCategories"));
        await migrator.MigrateAsync(removeCategory);
        await migrator.MigrateAsync(previous);
        Assert.Equal("t", (await fixture.Query($"SELECT relforcerowsecurity FROM pg_class WHERE oid = '" + schema + ".content_categories'::regclass"))[0][0][..1].ToLowerInvariant());
        await migrator.MigrateAsync(removeCategory);
        using var privateFiles=new BizConnect.Testing.TemporaryPrivateFiles();
        await privateFiles.CopyLegacyAsync(db,new BizConnect.Storage.PrivateFileTable("article_files","file_id","tenant_id","article"));
        var state = await provisioner.EnsureAsync(tenant, default);
        Assert.Equal("READY", state.Status);
        Assert.Equal(provisioner.KnownMigrations(), state.AppliedMigrations);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Empty(await fixture.Query($"SELECT 1 FROM information_schema.columns WHERE table_schema = '{schema}' AND table_name = 'articles' AND column_name = 'category_id'"));
        Assert.Empty(await fixture.Query($"SELECT 1 FROM information_schema.tables WHERE table_schema = '{schema}' AND table_name = 'content_categories'"));
        Assert.Empty(await fixture.Query("SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'articles' AND column_name = 'category_id'"));
        Assert.Empty(await fixture.Query("SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'content_categories'"));

        var kept = await db.Articles.Include(x => x.Media).SingleAsync();
        Assert.Equal(("Keep title", "Keep body", ArticleStatus.PUBLISHED, ContentVisibility.PUBLIC, "MARKDOWN", 2L),
            (kept.Title, kept.Body, kept.Status, kept.Visibility, kept.BodyFormat, kept.Version));
        Assert.Equal(file.ToString(), kept.CoverObjectKey);
        Assert.Single(kept.Media);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, (await new ArticleWorkspaceStore(db,privateFiles.Storage).FileAsync(tenant,file,default))!.Content);
        Assert.Single(await db.ArticleReads.ToListAsync());
        var historical = await new ArticleWorkspaceStore(db,privateFiles.Storage).RevisionAsync(article, revision, default);
        Assert.Equal("Old title", historical!.Content.Title);
        Assert.Equal("Old body", historical.Content.Body);
        Assert.True(JsonNode.Parse((await db.ArticleRevisions.SingleAsync()).Snapshot)!.AsObject().ContainsKey("Category"));

        // Retrying the upgrade must not duplicate or remove the preserved data.
        await provisioner.EnsureAsync(tenant, default);
        Assert.Equal(1, await db.Articles.CountAsync());
        Assert.Equal(1, await db.ArticleRevisions.CountAsync());

        // Category removal is schema-only. The later file cutover is deliberately not downgraded with live objects.
        var fileDown=await Assert.ThrowsAsync<PostgresException>(()=>migrator.MigrateAsync(previous));
        Assert.Contains("restore bytes",fileDown.MessageText);
        Assert.Equal(new byte[] {1,2,3,4},(await new ArticleWorkspaceStore(db,privateFiles.Storage).FileAsync(tenant,file,default))!.Content);
    }
}
