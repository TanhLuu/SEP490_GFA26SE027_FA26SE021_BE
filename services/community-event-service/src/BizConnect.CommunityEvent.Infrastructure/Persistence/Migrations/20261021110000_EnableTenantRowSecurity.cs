using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <summary>PostgreSQL row-level security on every table with a tenant column (public and every association schema, which replays this migration). Raw SQL only: the EF model
    /// does not change. Down removes the policies and restores the previous behaviour without touching data.</summary>
    [DbContext(typeof(CommunityEventDbContext))]
    [Migration("20261021110000_EnableTenantRowSecurity")]
    public partial class EnableTenantRowSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    item record;
                    predicate text;
                BEGIN
                    -- Every base table of this schema with a tenant column. Association-scoped sessions (app.tenant_scope = 'tenant')
                    -- see and write only rows of app.tenant_id; service-wide sessions (workers, migrations, platform administration)
                    -- keep full access. Nullable tenant columns mark platform-wide rows, which stay readable.
                    FOR item IN
                        SELECT c.table_name, c.column_name, c.is_nullable = 'YES' AS nullable
                        FROM information_schema.columns c
                        JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                        WHERE c.table_schema = current_schema() AND c.column_name IN ('tenant_id', 'TenantId') AND c.data_type = 'uuid'
                          AND c.table_name <> 'community_tenant_schemas'
                        ORDER BY c.table_name
                    LOOP
                        predicate := format($f$coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR %I = nullif(current_setting('app.tenant_id', true), '')::uuid$f$, item.column_name)
                            || CASE WHEN item.nullable THEN format($f$ OR %I IS NULL$f$, item.column_name) ELSE '' END;
                        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', item.table_name);
                        EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY', item.table_name);
                        EXECUTE format('DROP POLICY IF EXISTS bizconnect_tenant_isolation ON %I', item.table_name);
                        EXECUTE format('CREATE POLICY bizconnect_tenant_isolation ON %I USING (%s) WITH CHECK (%s)', item.table_name, predicate, predicate);
                    END LOOP;
                END $$;
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE item record;
                BEGIN
                    FOR item IN
                        SELECT tablename FROM pg_policies WHERE schemaname = current_schema() AND policyname = 'bizconnect_tenant_isolation'
                    LOOP
                        EXECUTE format('DROP POLICY IF EXISTS bizconnect_tenant_isolation ON %I', item.tablename);
                        EXECUTE format('ALTER TABLE %I NO FORCE ROW LEVEL SECURITY', item.tablename);
                        EXECUTE format('ALTER TABLE %I DISABLE ROW LEVEL SECURITY', item.tablename);
                    END LOOP;
                END $$;
""");
        }
    }
}
