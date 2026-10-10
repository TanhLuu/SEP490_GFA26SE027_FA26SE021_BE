using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveMetricCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "MetricSnapshot" IN ACCESS EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "MetricSnapshot" WHERE currency IS NOT NULL AND currency <> 'VND') THEN
                        RAISE EXCEPTION 'Cannot remove metric currency while non-VND rows exist.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "MetricSnapshot" GROUP BY metric_definition_id, tenant_id, dimension_type, dimension_id, period_start, period_end HAVING count(*) > 1) THEN
                        RAISE EXCEPTION 'Cannot remove metric currency while duplicate metric dimensions exist.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropIndex(
                name: "IX_MetricSnapshot_metric_definition_id_tenant_id_dimension_typ~",
                table: "MetricSnapshot");

            migrationBuilder.DropCheckConstraint(
                name: "ck_snapshot_currency",
                table: "MetricSnapshot");

            migrationBuilder.DropColumn(
                name: "currency",
                table: "MetricSnapshot");

            migrationBuilder.CreateIndex(
                name: "IX_MetricSnapshot_metric_definition_id_tenant_id_dimension_typ~",
                table: "MetricSnapshot",
                columns: new[] { "metric_definition_id", "tenant_id", "dimension_type", "dimension_id", "period_start", "period_end" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MetricSnapshot_metric_definition_id_tenant_id_dimension_typ~",
                table: "MetricSnapshot");

            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "MetricSnapshot",
                type: "char(3)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MetricSnapshot_metric_definition_id_tenant_id_dimension_typ~",
                table: "MetricSnapshot",
                columns: new[] { "metric_definition_id", "tenant_id", "dimension_type", "dimension_id", "period_start", "period_end", "currency" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_snapshot_currency",
                table: "MetricSnapshot",
                sql: "currency IS NULL OR currency ~ '^[A-Z]{3}$'");
        }
    }
}
