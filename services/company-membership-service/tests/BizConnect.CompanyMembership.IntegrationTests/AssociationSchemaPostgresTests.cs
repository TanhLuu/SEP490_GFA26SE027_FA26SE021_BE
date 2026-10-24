using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

/// <summary>Per-association schemas for company-membership on a disposable PostgreSQL: association tables in
/// t_&lt;tenant&gt;, platform-wide tables in public, company-wide reads spanning schemas.</summary>
[Collection("PostgreSQL")]
public sealed class AssociationSchemaPostgresTests(PostgreSqlFixture fixture)
{
    private static string TaxId() => Random.Shared.NextInt64(1_000_000_000, 9_999_999_999).ToString();

    private static TenantSchemaRegistry Registry(TestDatabase database) =>
        new(NpgsqlDataSource.Create(database.Connection), TimeProvider.System, "public.membership_tenant_schemas");

    private static TenantSchemaProvisioner Provisioner(TestDatabase database, TenantSchemaRegistry registry) => new(database.Connection, registry,
        (connection, schema) => new CompanyMembershipAssociationDbContext(TenantSchemaProvisioner.Options<CompanyMembershipAssociationDbContext>(connection, schema)),
        "membership-tenant-schema", MembershipAssociationBaseline.InitializeAsync);

    private static CompanyMembershipDbContext Db(TestDatabase database, TenantStorageMode mode, TenantSchemaRegistry registry)
    {
        var session = new TenantSessionInterceptor(new SchemaTenantSearchPath(mode, registry, "pg_catalog"));
        return new(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(database.Connection)
            .AddInterceptors(session, new TenantCommandGuard(session)).Options);
    }

    private static (MembershipPackage Package, Membership Member) Membership(Guid tenant, Guid company)
    {
        var now = DateTimeOffset.UtcNow;
        var package = new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = tenant, Code = "P" + Guid.NewGuid().ToString("N")[..8], Name = "Gói",
            Status = ActiveStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        var member = new Membership { MembershipId = Guid.NewGuid(), TenantId = tenant, CompanyId = company, PackageId = package.PackageId,
            SourceType = MembershipSourceType.ADMIN_IMPORT, Status = MembershipStatus.ACTIVE, StartsAt = now, ActivatedAt = now, CreatedAt = now, UpdatedAt = now };
        return (package, member);
    }

    private static Company Company() => new() { CompanyId = Guid.NewGuid(), TaxId = TaxId(), LegalName = "Công ty", DisplayName = "Công ty",
        Status = CompanyStatus.ACTIVE, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };

    [Fact]
    public async Task Association_rows_live_in_their_schema_and_company_wide_reads_span_them()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var registry = Registry(database);
        var provisioner = Provisioner(database, registry);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Assert.Equal("READY", (await provisioner.EnsureAsync(a, default)).Status);
        Assert.Equal("READY", (await provisioner.EnsureAsync(b, default)).Status);
        Assert.Equal("READY", (await provisioner.EnsureAsync(a, default)).Status);
        Assert.Equal(provisioner.KnownMigrations(), (await registry.FindAsync(a, default))!.AppliedMigrations);
        // Only association tables are created in the schema; platform tables stay in public.
        Assert.Empty(await database.StringsAsync($"SELECT tablename FROM pg_tables WHERE schemaname = '{TenantSchemaNames.For(a)}' AND tablename IN ('Company', 'Industry', 'OutboxMessage')"));
        Assert.Empty(await database.StringsAsync($"SELECT tablename FROM pg_tables WHERE schemaname = '{TenantSchemaNames.For(a)}' AND tablename IN ('MembershipBenefitDefinition', 'MembershipPackageVersionBenefit', 'MembershipBenefitUsage')"));
        Assert.Equal(1L, await database.ScalarAsync<long>($"SELECT count(*) FROM pg_tables WHERE schemaname='{TenantSchemaNames.For(a)}' AND tablename='MembershipAllowanceUsage'"));

        var company = Company();
        await using (var service = Db(database, TenantStorageMode.Isolated, registry))
        {
            service.Add(company);   // Service-wide scope still reaches the schema-qualified platform tables.
            await service.SaveChangesAsync();
        }
        var (packageA, memberA) = Membership(a, company.CompanyId);
        var (packageB, memberB) = Membership(b, company.CompanyId);
        foreach (var (tenant, package, member) in new[] { (a, packageA, memberA), (b, packageB, memberB) })
            using (TenantData.ForTenant(tenant))
            {
                await using var db = Db(database, TenantStorageMode.Isolated, registry);
                db.AddRange(package, member);
                await db.SaveChangesAsync();
            }
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM public.\"Membership\""));
        Assert.Equal(1L, await database.ScalarAsync<long>($"SELECT count(*) FROM \"{TenantSchemaNames.For(a)}\".\"Membership\""));
        Assert.Equal(1L, await database.ScalarAsync<long>($"SELECT count(*) FROM \"{TenantSchemaNames.For(b)}\".\"Membership\""));
        // Test FORCE RLS as a non-superuser: even a direct query of B's schema cannot read B while scoped to A.
        await using (var connection = new NpgsqlConnection(database.Connection))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            var schemaB = TenantSchemaNames.Quote(TenantSchemaNames.For(b));
            await using var command = new NpgsqlCommand($"CREATE ROLE allowance_rls_reader NOSUPERUSER NOBYPASSRLS; GRANT USAGE ON SCHEMA {schemaB} TO allowance_rls_reader; GRANT SELECT ON {schemaB}.\"Membership\" TO allowance_rls_reader; SET LOCAL ROLE allowance_rls_reader; SET LOCAL app.tenant_scope='tenant'; SET LOCAL app.tenant_id='{a:D}'; SELECT count(*) FROM {schemaB}.\"Membership\"", connection, transaction);
            Assert.Equal(0L, await command.ExecuteScalarAsync());
            command.CommandText=$"SET LOCAL app.tenant_id='{b:D}'; SELECT count(*) FROM {schemaB}.\"Membership\"";
            Assert.Equal(1L, await command.ExecuteScalarAsync());
            await transaction.RollbackAsync();
        }

        await using (var system = Db(database, TenantStorageMode.Isolated, registry))
        {
            // Without an association scope the association tables are unreachable: no silent read of legacy rows.
            var error = await Assert.ThrowsAsync<PostgresException>(() => system.Memberships.CountAsync());
            Assert.Equal(PostgresErrorCodes.UndefinedTable, error.SqlState);
        }

        await using (var db = Db(database, TenantStorageMode.Isolated, registry))
        {
            var store = new CompanyStore(db, new TenantFanOut(new(TenantStorageMode.Isolated), registry));
            // One company's memberships from every association.
            Assert.Equal(2, (await store.ListAsync<Membership>(x => x.CompanyId == company.CompanyId, default)).Count);
            var page = await store.PageAsync<Membership>(x => x.CompanyId == company.CompanyId, x => x.MembershipId, 1, 1, default);
            Assert.Equal(2, page.Total);
            Assert.Equal(new[] { memberA.MembershipId, memberB.MembershipId }.Min(x => x.ToString("D")), page.Items.Single().MembershipId.ToString("D"));
            // A lookup by key finds the owning association and writes there.
            var found = await store.FindAsync<Membership>(x => x.MembershipId == memberA.MembershipId, default);
            found!.EndsAt = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
            await store.SaveAsync(default);
            // Once the request belongs to association A it stays there: B's rows are not visible to it.
            Assert.Null(await store.FindAsync<Membership>(x => x.MembershipId == memberB.MembershipId, default));
        }
        Assert.Equal(1L, await database.ScalarAsync<long>(
            $"SELECT count(*) FROM \"{TenantSchemaNames.For(a)}\".\"Membership\" WHERE membership_id = '{memberA.MembershipId}' AND ends_at = '2030-01-01T00:00:00Z'"));
        Assert.Equal(0L, await database.ScalarAsync<long>($"SELECT count(*) FROM \"{TenantSchemaNames.For(b)}\".\"Membership\" WHERE ends_at IS NOT NULL"));
    }

    [Fact]
    public async Task Cutover_moves_association_rows_and_leaves_platform_tables_in_public()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var registry = Registry(database);
        var provisioner = Provisioner(database, registry);
        var tenant = Guid.NewGuid();
        var company = Company();
        var (package, member) = Membership(tenant, company.CompanyId);
        await using (var shared = database.OpenContext())
        {
            shared.AddRange(company, package, member);
            await shared.SaveChangesAsync();
        }
        var cutover = new TenantSchemaCutover(registry, provisioner, MembershipTenantCutover.Model());
        var plan = await cutover.RunAsync(dryRun: true, default);
        Assert.Equal(1, plan.Tenants.Single().Tables.Single(t => t.Table == "Membership").Rows);
        var report = await cutover.RunAsync(dryRun: false, default);
        Assert.Equal("COPIED", report.Tenants.Single().Outcome);
        var schema = TenantSchemaNames.For(tenant);
        Assert.Equal(1L, await database.ScalarAsync<long>($"SELECT count(*) FROM \"{schema}\".\"Membership\""));
        Assert.Equal(1L, await database.ScalarAsync<long>($"SELECT count(*) FROM \"{schema}\".\"MembershipPackage\""));
        // Platform rows stay only in public; public association rows are kept (switching back to Shared stays possible).
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM public.\"Company\""));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM public.\"Membership\""));
        Assert.Equal("ALREADY_READY", (await cutover.RunAsync(dryRun: false, default)).Tenants.Single().Outcome);
    }
    [Fact]
    public async Task InvitationPackageRemovalCoversPublicAndTwoTenantSchemasWithoutChangingInvitationDecisions()
    {
        await using var database=await fixture.CreateDatabaseAsync();
        async Task RunScript(string text) {await using var connection=new NpgsqlConnection(database.Connection);await connection.OpenAsync();await using var command=new NpgsqlCommand(text,connection);await command.ExecuteNonQueryAsync();}
        var registry=Registry(database);var provisioner=Provisioner(database,registry);
        var tenants=new[]{Guid.NewGuid(),Guid.NewGuid()};
        foreach(var tenant in tenants)Assert.Equal("READY",(await provisioner.EnsureAsync(tenant,default)).Status);
        var schemas=new[]{"public"}.Concat(tenants.Select(TenantSchemaNames.For)).ToArray();
        await using var shared=database.OpenContext();
        var migrator=shared.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>();
        await migrator.MigrateAsync("20261023133640_SimplifyMembershipPackageAllowances");
        var company=Company();shared.Companies.Add(company);await shared.SaveChangesAsync();
        foreach(var schema in schemas)
        {
            var invitation=Guid.NewGuid();var tenant=tenants[0];
            await shared.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO public.\"MembershipInvitation\" (invitation_id,tenant_id,company_id,invited_by_account_id,status,created_at) VALUES ({invitation},{tenant},{company.CompanyId},{Guid.NewGuid()},'ACCEPTED',{DateTimeOffset.UtcNow})");
            if(schema!="public")await RunScript($"INSERT INTO \"{schema}\".\"MembershipInvitation\" SELECT * FROM public.\"MembershipInvitation\" WHERE invitation_id='{invitation}'");
        }
        string Snapshot(string schema)=>$"SELECT coalesce(jsonb_agg(to_jsonb(i)-'proposed_package_id' ORDER BY invitation_id),'[]'::jsonb)::text FROM \"{schema}\".\"MembershipInvitation\" i";
        var before=new Dictionary<string,string>();foreach(var schema in schemas)before[schema]=await database.ScalarAsync<string>(Snapshot(schema));
        var scripts=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../../tools/development/remove-invitation-package"));
        var dbName=new NpgsqlConnectionStringBuilder(database.Connection).Database!;
        var sql=await File.ReadAllTextAsync(Path.Combine(scripts,"UP.sql"));
        Assert.Contains(InvitationPackageSchemaMigration.UpgradeAll,sql);
        await RunScript(sql.Replace("current_database()<>'company_membership_db'",$"current_database()<>'{dbName}'"));
        Assert.Equal(0L,await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_name='MembershipInvitation' AND column_name='proposed_package_id'"));
        foreach(var schema in schemas)Assert.Equal(before[schema],await database.ScalarAsync<string>(Snapshot(schema)));
        foreach(var tenant in tenants)
        {
            Assert.Equal(provisioner.KnownMigrations(),(await registry.FindAsync(tenant,default))!.AppliedMigrations);
            Assert.Equal("READY",(await provisioner.EnsureAsync(tenant,default)).Status);
        }
        Assert.False(shared.Database.HasPendingModelChanges());
        var down=await File.ReadAllTextAsync(Path.Combine(scripts,"DOWN.sql"));
        Assert.Contains(InvitationPackageSchemaMigration.DowngradeAll,down);
        await RunScript(down.Replace("current_database()<>'company_membership_db'",$"current_database()<>'{dbName}'"));
        Assert.Equal(3L,await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_name='MembershipInvitation' AND column_name='proposed_package_id'"));
        await migrator.MigrateAsync();await using var refreshed=database.OpenContext();Assert.False(refreshed.Database.HasPendingModelChanges());
    }

}
