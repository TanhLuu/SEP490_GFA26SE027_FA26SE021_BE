using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <summary>Registry of per-association schemas. Not part of the EF model: it lives only in public and is read
    /// outside EF. Association schemas replay every migration, so the statement is schema-qualified and idempotent.</summary>
    [DbContext(typeof(CommunityEventDbContext))]
    [Migration("20261021100000_AddTenantSchemaRegistry")]
    public partial class AddTenantSchemaRegistry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS public.community_tenant_schemas (
                    tenant_id uuid PRIMARY KEY,
                    schema_name varchar(34) NOT NULL UNIQUE,
                    status varchar(20) NOT NULL,
                    applied_migrations integer NOT NULL DEFAULT 0,
                    failure_code varchar(64),
                    created_at timestamptz NOT NULL,
                    updated_at timestamptz NOT NULL,
                    CONSTRAINT ck_community_tenant_schema_name CHECK (schema_name = 't_' || replace(tenant_id::text, '-', '')),
                    CONSTRAINT ck_community_tenant_schema_status CHECK (status IN ('PROVISIONING', 'READY', 'FAILED')),
                    CONSTRAINT ck_community_tenant_schema_migrations CHECK (applied_migrations >= 0)
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rolling back an association schema must not remove the shared registry.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF current_schema() = 'public' THEN DROP TABLE IF EXISTS public.community_tenant_schemas; END IF;
                END $$;
                """);
        }
    }
}
