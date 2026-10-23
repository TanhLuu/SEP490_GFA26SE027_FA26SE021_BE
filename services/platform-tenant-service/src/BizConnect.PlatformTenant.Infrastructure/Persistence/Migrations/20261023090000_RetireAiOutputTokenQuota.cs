using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <summary>Packages no longer carry a per-request AI output limit; the AI usage policy and the model own it.
    /// Raw SQL only: the EF model does not change. The removed package limits are not restored by Down.</summary>
    [DbContext(typeof(PlatformTenantDbContext))]
    [Migration("20261023090000_RetireAiOutputTokenQuota")]
    public partial class RetireAiOutputTokenQuota : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM plan_version_quotas
                WHERE quota_id IN (SELECT quota_id FROM quota_definitions WHERE code = 'AI_OUTPUT_TOKENS');
                DELETE FROM tenant_usage_snapshots
                WHERE quota_id IN (SELECT quota_id FROM quota_definitions WHERE code = 'AI_OUTPUT_TOKENS');
                DELETE FROM quota_definitions WHERE code = 'AI_OUTPUT_TOKENS';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The quota is no longer part of the catalog; a rollback must not advertise a retired limit.
        }
    }
}
