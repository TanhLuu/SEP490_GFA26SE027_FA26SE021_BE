using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveTenantSuspension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Keep legacy denied tenants denied without bypassing close/export guards.
            // Preserve row IDs, timestamps, lifecycle versions and audit actors.
            migrationBuilder.Sql("UPDATE tenants SET status = 'CLOSING' WHERE status = 'SUSPENDED';");
            migrationBuilder.Sql("UPDATE tenant_status_history SET from_status = 'CLOSING' WHERE from_status = 'SUSPENDED';");
            migrationBuilder.Sql("UPDATE tenant_status_history SET to_status = 'CLOSING' WHERE to_status = 'SUSPENDED';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // CLOSING is supported by the previous code too. Legacy suspended rows
            // cannot be distinguished safely after normalization; do not rewrite them.
        }
    }
}
