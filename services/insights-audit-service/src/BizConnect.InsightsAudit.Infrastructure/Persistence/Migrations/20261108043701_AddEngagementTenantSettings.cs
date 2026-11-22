using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEngagementTenantSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "engagement_tenant_settings",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    share_for_training = table.Column<bool>(type: "boolean", nullable: false),
                    threshold = table.Column<decimal>(type: "numeric(3,2)", precision: 3, scale: 2, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_engagement_tenant_settings", x => x.tenant_id);
                    table.CheckConstraint("ck_engagement_tenant_settings_threshold", "threshold IS NULL OR (threshold >= 0.05 AND threshold <= 0.95)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_engagement_tenant_settings_share_for_training",
                table: "engagement_tenant_settings",
                column: "share_for_training",
                filter: "share_for_training");

            // Same association isolation as every other tenant table (EnableTenantRowSecurity).
            const string predicate = "coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid";
            migrationBuilder.Sql("ALTER TABLE engagement_tenant_settings ENABLE ROW LEVEL SECURITY;");
            migrationBuilder.Sql("ALTER TABLE engagement_tenant_settings FORCE ROW LEVEL SECURITY;");
            migrationBuilder.Sql($"CREATE POLICY bizconnect_tenant_isolation ON engagement_tenant_settings USING ({predicate}) WITH CHECK ({predicate});");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "engagement_tenant_settings");
        }
    }
}
