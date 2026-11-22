using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <summary>The association schema registry keeps only what the service reads: status, applied migrations and
    /// failure code. Raw SQL only: the EF model does not change. Association schemas replay every migration, so the
    /// statement is schema-qualified and idempotent; Down acts on public only and restores the timestamps as of now.</summary>
    [DbContext(typeof(CommunityEventDbContext))]
    [Migration("20261023120000_TrimTenantSchemaRegistry")]
    public partial class TrimTenantSchemaRegistry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE public.community_tenant_schemas DROP COLUMN IF EXISTS created_at, DROP COLUMN IF EXISTS updated_at;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF current_schema() = 'public' THEN
                        ALTER TABLE public.community_tenant_schemas
                            ADD COLUMN IF NOT EXISTS created_at timestamptz NOT NULL DEFAULT now(),
                            ADD COLUMN IF NOT EXISTS updated_at timestamptz NOT NULL DEFAULT now();
                        ALTER TABLE public.community_tenant_schemas ALTER COLUMN created_at DROP DEFAULT, ALTER COLUMN updated_at DROP DEFAULT;
                    END IF;
                END $$;
                """);
        }
    }
}
