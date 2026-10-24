using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Infrastructure;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

/// <summary>Per-association schemas on a real PostgreSQL (dedicated empty test database only).</summary>
[Collection("PostgreSQL")]
[Trait("Category", "PostgreSQL")]
public sealed class TenantSchemaPostgresTests(PostgresFixture fixture)
{
    private TenantSchemaRegistry Registry() => new(NpgsqlDataSource.Create(fixture.Connection), TimeProvider.System, "public.community_tenant_schemas");

    private TenantSchemaProvisioner Provisioner(TenantSchemaRegistry registry) => new(fixture.Connection, registry,
        (connection, schema) => new CommunityEventDbContext(TenantSchemaProvisioner.Options<CommunityEventDbContext>(connection, schema)), "community-tenant-schema");

    private CommunityEventDbContext Db(TenantStorageMode mode, TenantSchemaRegistry registry, string? restrictedConnection = null)
    {
        var session = new TenantSessionInterceptor(new SchemaTenantSearchPath(mode, registry, "public"));
        return restrictedConnection is null ? fixture.NewDb(session, new TenantCommandGuard(session))
            : new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>()
                .UseNpgsql(restrictedConnection).AddInterceptors(session, new TenantCommandGuard(session)).Options);
    }

    [PostgresFact]
    public async Task Provisioning_creates_a_complete_schema_once_and_is_idempotent()
    {
        var registry = Registry();
        var provisioner = Provisioner(registry);
        var tenant = Guid.NewGuid();
        var first = await provisioner.EnsureAsync(tenant, default);
        var second = await provisioner.EnsureAsync(tenant, default);
        var known = provisioner.KnownMigrations();
        Assert.Equal(("READY", known), (first.Status, first.AppliedMigrations));
        Assert.Equal(("READY", known), (second.Status, second.AppliedMigrations));
        var schema = TenantSchemaNames.For(tenant);
        Assert.Equal(known.ToString(), (await fixture.Query($"SELECT count(*) FROM \"{schema}\".\"__EFMigrationsHistory\""))[0][0]);
        await using var model = fixture.NewDb();
        var tables = (await fixture.Query($"SELECT tablename FROM pg_tables WHERE schemaname = '{schema}' AND tablename <> '__EFMigrationsHistory' ORDER BY tablename"))
            .Select(r => r[0]).ToArray();
        Assert.Equal(model.Model.GetEntityTypes().Select(e => e.GetTableName()!).Distinct().Order(StringComparer.Ordinal), tables);
        // The registry stays shared; it is never duplicated into an association schema.
        Assert.Empty(await fixture.Query($"SELECT 1 FROM pg_tables WHERE schemaname = '{schema}' AND tablename = 'community_tenant_schemas'"));
    }

    [PostgresFact]
    public async Task Isolated_storage_never_returns_another_associations_rows()
    {
        var registry = Registry();
        var provisioner = Provisioner(registry);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await provisioner.EnsureAsync(a, default);
        await provisioner.EnsureAsync(b, default);
        using (TenantData.ForTenant(a))
        {
            await using var db = Db(TenantStorageMode.Isolated, registry);
            db.ContentCategories.Add(ContentCategory.Create(a, "Chính sách", null, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }
        using (TenantData.ForTenant(b))
        {
            await using var db = Db(TenantStorageMode.Isolated, registry);
            // Even a query without any tenant filter sees only B's schema.
            Assert.Equal(0, await db.ContentCategories.CountAsync());
        }
        using (TenantData.ForTenant(a))
        {
            await using var db = Db(TenantStorageMode.Isolated, registry);
            Assert.Equal(1, await db.ContentCategories.CountAsync());
            // A connection kept open across a scope change is re-scoped before its next command.
            await db.Database.OpenConnectionAsync();
            using (TenantData.ForTenant(b)) Assert.Equal(0, await db.ContentCategories.CountAsync());
            Assert.Equal(1, await db.ContentCategories.CountAsync());
        }
        Assert.Equal("0", (await fixture.Query($"SELECT count(*) FROM public.content_categories WHERE tenant_id = '{a}'"))[0][0]);
        using (TenantData.ForTenant(Guid.NewGuid()))
        {
            await using var db = Db(TenantStorageMode.Isolated, registry);
            var error = await Record.ExceptionAsync(() => db.ContentCategories.CountAsync());
            Assert.NotNull(error);
            Assert.True(error is TenantStorageUnavailableException || error.InnerException is TenantStorageUnavailableException);
        }
    }

    [PostgresFact]
    public async Task Row_security_confines_association_requests_even_without_a_tenant_filter()
    {
        var registry = Registry();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        await using (var service = Db(TenantStorageMode.Shared, registry))
        {
            service.ContentCategories.AddRange(ContentCategory.Create(a, "A", null, DateTimeOffset.UtcNow), ContentCategory.Create(b, "B", null, DateTimeOffset.UtcNow));
            await service.SaveChangesAsync();
        }
        Assert.Equal("t", (await fixture.Query("SELECT relforcerowsecurity FROM pg_class WHERE oid = 'public.content_categories'::regclass"))[0][0][..1].ToLowerInvariant());
        // PostgreSQL bootstrap users are superusers and bypass RLS even when FORCE is on.
        // Test the policy as a restricted, test-only role; never change a running application role.
        var role = "ce_rls_" + Guid.NewGuid().ToString("N");
        await fixture.Query($"CREATE ROLE {role} NOLOGIN NOSUPERUSER NOBYPASSRLS");
        await fixture.Query($"GRANT USAGE ON SCHEMA public TO {role}; GRANT SELECT, INSERT, UPDATE, DELETE ON public.content_categories TO {role}");
        var connection = new NpgsqlConnectionStringBuilder(fixture.Connection) { Options = "-c role=" + role }.ConnectionString;
        using (TenantData.ForTenant(a))
        {
            await using var db = Db(TenantStorageMode.Shared, registry, connection);
            // No WHERE tenant_id: the database still returns only A's rows.
            Assert.Equal([a], await db.ContentCategories.Where(c => c.TenantId == a || c.TenantId == b).Select(c => c.TenantId).Distinct().ToListAsync());
            // Writing a row for another association is rejected by the policy.
            db.ContentCategories.Add(ContentCategory.Create(b, "Ghi chéo", null, DateTimeOffset.UtcNow));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal("42501", Assert.IsType<PostgresException>(error.InnerException).SqlState);
        }
        await using (var service = Db(TenantStorageMode.Shared, registry))
            Assert.Equal(2, await service.ContentCategories.CountAsync(c => c.TenantId == a || c.TenantId == b));
    }

    [PostgresFact]
    public async Task Cutover_copies_each_association_into_its_schema_and_keeps_public_rows()
    {
        var registry = Registry();
        var provisioner = Provisioner(registry);
        var cutover = new TenantSchemaCutover(registry, provisioner, CommunityTenantCutover.Model());
        var x = Guid.NewGuid();
        var y = Guid.NewGuid();
        await using (var shared = Db(TenantStorageMode.Shared, registry))
        {
            shared.ContentCategories.AddRange(ContentCategory.Create(x, "Tin tức", null, DateTimeOffset.UtcNow),
                ContentCategory.Create(x, "Sự kiện", null, DateTimeOffset.UtcNow), ContentCategory.Create(y, "Hội chợ", null, DateTimeOffset.UtcNow));
            await shared.SaveChangesAsync();
        }

        var plan = await cutover.RunAsync(dryRun: true, default, [x, y]);
        Assert.All(plan.Tenants, t => Assert.Equal("PLANNED", t.Outcome));
        Assert.Equal(2, plan.Tenants.Single(t => t.TenantId == x).Tables.Single(t => t.Table == "content_categories").Rows);
        Assert.Null(await registry.FindAsync(x, default));

        var report = await cutover.RunAsync(dryRun: false, default, [x, y]);
        Assert.All(report.Tenants, t => Assert.Equal("COPIED", t.Outcome));
        Assert.Equal("2", (await fixture.Query($"SELECT count(*) FROM \"{TenantSchemaNames.For(x)}\".content_categories"))[0][0]);
        Assert.Equal("1", (await fixture.Query($"SELECT count(*) FROM \"{TenantSchemaNames.For(y)}\".content_categories"))[0][0]);
        Assert.Equal("0", (await fixture.Query($"SELECT count(*) FROM \"{TenantSchemaNames.For(y)}\".content_categories WHERE tenant_id = '{x}'"))[0][0]);
        // Source rows are only read, so switching back to Shared restores the previous state.
        Assert.Equal("3", (await fixture.Query($"SELECT count(*) FROM public.content_categories WHERE tenant_id IN ('{x}', '{y}')"))[0][0]);
        Assert.Equal("READY", (await registry.FindAsync(x, default))!.Status);

        // Running again never copies twice.
        Assert.All((await cutover.RunAsync(dryRun: false, default, [x, y])).Tenants, t => Assert.Equal("ALREADY_READY", t.Outcome));
        Assert.Equal("2", (await fixture.Query($"SELECT count(*) FROM \"{TenantSchemaNames.For(x)}\".content_categories"))[0][0]);
    }
}
