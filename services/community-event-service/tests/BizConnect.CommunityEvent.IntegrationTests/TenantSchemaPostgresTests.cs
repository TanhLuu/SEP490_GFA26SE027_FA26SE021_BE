using BizConnect.CommunityEvent.Domain;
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
    private static Article Draft(Guid tenant, string title) =>
        Article.Create(tenant, Guid.NewGuid(), title, null, "Body", ContentVisibility.PUBLIC, [], DateTimeOffset.UtcNow);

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
            db.Articles.Add(Draft(a, "Chính sách"));
            await db.SaveChangesAsync();
        }
        using (TenantData.ForTenant(b))
        {
            await using var db = Db(TenantStorageMode.Isolated, registry);
            // Even a query without any tenant filter sees only B's schema.
            Assert.Equal(0, await db.Articles.CountAsync());
        }
        using (TenantData.ForTenant(a))
        {
            await using var db = Db(TenantStorageMode.Isolated, registry);
            Assert.Equal(1, await db.Articles.CountAsync());
            // A connection kept open across a scope change is re-scoped before its next command.
            await db.Database.OpenConnectionAsync();
            using (TenantData.ForTenant(b)) Assert.Equal(0, await db.Articles.CountAsync());
            Assert.Equal(1, await db.Articles.CountAsync());
        }
        Assert.Equal("0", (await fixture.Query($"SELECT count(*) FROM public.articles WHERE tenant_id = '{a}'"))[0][0]);
        using (TenantData.ForTenant(Guid.NewGuid()))
        {
            await using var db = Db(TenantStorageMode.Isolated, registry);
            var error = await Record.ExceptionAsync(() => db.Articles.CountAsync());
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
            service.Articles.AddRange(Draft(a, "A"), Draft(b, "B"));
            await service.SaveChangesAsync();
        }
        Assert.Equal("t", (await fixture.Query("SELECT relforcerowsecurity FROM pg_class WHERE oid = 'public.articles'::regclass"))[0][0][..1].ToLowerInvariant());
        // PostgreSQL bootstrap users are superusers and bypass RLS even when FORCE is on.
        // Test the policy as a restricted, test-only role; never change a running application role.
        var role = "ce_rls_" + Guid.NewGuid().ToString("N");
        await fixture.Query($"CREATE ROLE {role} NOLOGIN NOSUPERUSER NOBYPASSRLS");
        await fixture.Query($"GRANT USAGE ON SCHEMA public TO {role}; GRANT SELECT, INSERT, UPDATE, DELETE ON public.articles TO {role}");
        var connection = new NpgsqlConnectionStringBuilder(fixture.Connection) { Options = "-c role=" + role }.ConnectionString;
        using (TenantData.ForTenant(a))
        {
            await using var db = Db(TenantStorageMode.Shared, registry, connection);
            // No WHERE tenant_id: the database still returns only A's rows.
            Assert.Equal([a], await db.Articles.Where(c => c.TenantId == a || c.TenantId == b).Select(c => c.TenantId).Distinct().ToListAsync());
            // Writing a row for another association is rejected by the policy.
            db.Articles.Add(Draft(b, "Ghi chéo"));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal("42501", Assert.IsType<PostgresException>(error.InnerException).SqlState);
        }
        await using (var service = Db(TenantStorageMode.Shared, registry))
            Assert.Equal(2, await service.Articles.CountAsync(c => c.TenantId == a || c.TenantId == b));
    }

}
