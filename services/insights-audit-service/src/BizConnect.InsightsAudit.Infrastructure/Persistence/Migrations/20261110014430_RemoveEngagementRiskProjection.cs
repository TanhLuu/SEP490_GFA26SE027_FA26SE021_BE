using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveEngagementRiskProjection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EngagementRiskProjection");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EngagementRiskProjection",
                columns: table => new
                {
                    engagement_risk_projection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    context_json = table.Column<string>(type: "jsonb", nullable: true),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_calculated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EngagementRiskProjection", x => x.engagement_risk_projection_id);
                    table.CheckConstraint("ck_engagement_context", "context_json IS NULL OR (jsonb_typeof(context_json) = 'object' AND octet_length(context_json::text) <= 16384)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EngagementRiskProjection_tenant_id_company_id",
                table: "EngagementRiskProjection",
                columns: new[] { "tenant_id", "company_id" },
                unique: true);

            migrationBuilder.Sql("""
                ALTER TABLE "EngagementRiskProjection" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "EngagementRiskProjection" FORCE ROW LEVEL SECURITY;
                CREATE POLICY bizconnect_tenant_isolation ON "EngagementRiskProjection"
                USING (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant'
                    OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid)
                WITH CHECK (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant'
                    OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid);
                """);
        }
    }
}
