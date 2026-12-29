using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Metadata;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
/// <summary>New empty association schemas start at the current model, without replaying retired shared catalogues.</summary>
public static class MembershipAssociationBaseline
{
    public static IReadOnlyList<MigrationOperation> Operations(DbContext db)
    {
        var model = db.GetService<IDesignTimeModel>().Model;
        return db.GetService<IMigrationsModelDiffer>().GetDifferences(null, model.GetRelationalModel()).Where(operation => operation is not InsertDataOperation { Schema: "public" } and not UpdateDataOperation { Schema: "public" } and not DeleteDataOperation { Schema: "public" }).ToArray();
    }

    public static async Task InitializeAsync(DbContext db, string schema, CancellationToken ct)
    {
        _ = TenantSchemaNames.Quote(schema);
        var tables = await db.Database.SqlQueryRaw<int>("SELECT count(*)::integer AS \"Value\" FROM information_schema.tables WHERE table_schema={0} AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory'", schema).SingleAsync(ct);
        if (tables != 0)
            throw new InvalidOperationException("An unversioned association schema is not empty; refuse to baseline it.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var model = db.GetService<IDesignTimeModel>().Model;
        foreach (var command in db.GetService<IMigrationsSqlGenerator>().Generate(Operations(db), model))
            await db.Database.ExecuteSqlRawAsync(command.CommandText, ct);
        await db.Database.ExecuteSqlRawAsync(RowSecurity(schema), ct);
        await db.Database.ExecuteSqlRawAsync(CompanyTenants.Index.AttachSql(CompanyTenants.Tables), ct);
        var history = db.GetService<IHistoryRepository>();
        await db.Database.ExecuteSqlRawAsync(history.GetCreateIfNotExistsScript(), ct);
        foreach (var migration in db.Database.GetMigrations())
            await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(migration, "8.0.11")), ct);
        await transaction.CommitAsync(ct);
    }

    public static string RowSecurity(string schema) => $$"""
        DO $rls$ DECLARE item record; predicate text; BEGIN
          FOR item IN SELECT table_name,column_name,is_nullable='YES' AS nullable FROM information_schema.columns
            WHERE table_schema='{{schema}}' AND column_name IN ('tenant_id','TenantId') AND data_type='uuid' LOOP
            predicate:=format($p$coalesce(current_setting('app.tenant_scope',true),'') <> 'tenant' OR %I=nullif(current_setting('app.tenant_id',true),'')::uuid$p$,item.column_name)
              || CASE WHEN item.nullable THEN format(' OR %I IS NULL',item.column_name) ELSE '' END;
            EXECUTE format('ALTER TABLE {{TenantSchemaNames.Quote(schema)}}.%I ENABLE ROW LEVEL SECURITY',item.table_name);
            EXECUTE format('ALTER TABLE {{TenantSchemaNames.Quote(schema)}}.%I FORCE ROW LEVEL SECURITY',item.table_name);
            EXECUTE format('CREATE POLICY bizconnect_tenant_isolation ON {{TenantSchemaNames.Quote(schema)}}.%I USING (%s) WITH CHECK (%s)',item.table_name,predicate,predicate);
          END LOOP;
        END $rls$;
        """;
}
