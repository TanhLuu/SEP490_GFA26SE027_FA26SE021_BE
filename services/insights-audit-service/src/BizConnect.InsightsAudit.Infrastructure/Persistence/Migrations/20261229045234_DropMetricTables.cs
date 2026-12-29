using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Daily metric snapshots were collected from the owner services but never shown anywhere; member analysis now takes its
    /// association list from the audit log. Down restores the two empty tables with their association isolation.
    /// </summary>
    public partial class DropMetricTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MetricSnapshot");

            migrationBuilder.DropTable(
                name: "MetricDefinition");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MetricDefinition",
                columns: table => new
                {
                    metric_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: true),
                    unit = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MetricDefinition", x => x.metric_definition_id);
                    table.CheckConstraint("ck_metric_unit", "unit IN ('COUNT','PERCENT','AMOUNT','SCORE')");
                });

            migrationBuilder.CreateTable(
                name: "MetricSnapshot",
                columns: table => new
                {
                    metric_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    captured_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    dimension_id = table.Column<Guid>(type: "uuid", nullable: true),
                    dimension_label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    dimension_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    metric_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numeric_value = table.Column<decimal>(type: "numeric(24,6)", precision: 24, scale: 6, nullable: false),
                    period_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MetricSnapshot", x => x.metric_snapshot_id);
                    table.CheckConstraint("ck_snapshot_dimension", "dimension_type IN ('NONE','PACKAGE','INDUSTRY') AND ((dimension_type = 'NONE' AND dimension_id IS NULL) OR (dimension_type <> 'NONE' AND dimension_id IS NOT NULL))");
                    table.CheckConstraint("ck_snapshot_period", "period_start < period_end");
                    table.ForeignKey(
                        name: "FK_MetricSnapshot_MetricDefinition_metric_definition_id",
                        column: x => x.metric_definition_id,
                        principalTable: "MetricDefinition",
                        principalColumn: "metric_definition_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MetricDefinition_code",
                table: "MetricDefinition",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MetricSnapshot_metric_definition_id_tenant_id_dimension_typ~",
                table: "MetricSnapshot",
                columns: new[] { "metric_definition_id", "tenant_id", "dimension_type", "dimension_id", "period_start", "period_end" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_MetricSnapshot_tenant_id_period_start_period_end",
                table: "MetricSnapshot",
                columns: new[] { "tenant_id", "period_start", "period_end" });

            // Same association isolation as every other table with a tenant column (see EnableTenantRowSecurity).
            migrationBuilder.Sql("""
                ALTER TABLE "MetricSnapshot" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "MetricSnapshot" FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS bizconnect_tenant_isolation ON "MetricSnapshot";
                CREATE POLICY bizconnect_tenant_isolation ON "MetricSnapshot"
                    USING (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid);
                """);
        }
    }
}
