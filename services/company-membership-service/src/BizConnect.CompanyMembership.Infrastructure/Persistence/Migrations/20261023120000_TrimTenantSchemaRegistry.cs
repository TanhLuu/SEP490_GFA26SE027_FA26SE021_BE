using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <summary>The association schema registry keeps only what the service reads: status, applied migrations and
    /// failure code. Raw SQL only: the EF model does not change. Down restores the timestamps as of now.</summary>
    [DbContext(typeof(CompanyMembershipDbContext))]
    [Migration("20261023120000_TrimTenantSchemaRegistry")]
    public partial class TrimTenantSchemaRegistry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE public.membership_tenant_schemas DROP COLUMN created_at, DROP COLUMN updated_at;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE public.membership_tenant_schemas
                    ADD COLUMN created_at timestamptz NOT NULL DEFAULT now(),
                    ADD COLUMN updated_at timestamptz NOT NULL DEFAULT now();
                ALTER TABLE public.membership_tenant_schemas ALTER COLUMN created_at DROP DEFAULT, ALTER COLUMN updated_at DROP DEFAULT;
                """);
        }
    }
}
