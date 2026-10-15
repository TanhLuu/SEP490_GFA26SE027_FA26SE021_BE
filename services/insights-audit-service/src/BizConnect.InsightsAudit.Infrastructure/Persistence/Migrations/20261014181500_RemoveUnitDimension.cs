using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnitDimension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_snapshot_dimension",
                table: "MetricSnapshot");

            migrationBuilder.AddCheckConstraint(
                name: "ck_snapshot_dimension",
                table: "MetricSnapshot",
                sql: "dimension_type IN ('NONE','PACKAGE','INDUSTRY','EVENT_TYPE','OTHER') AND ((dimension_type = 'NONE' AND dimension_id IS NULL) OR (dimension_type <> 'NONE' AND dimension_id IS NOT NULL))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_snapshot_dimension",
                table: "MetricSnapshot");

            migrationBuilder.AddCheckConstraint(
                name: "ck_snapshot_dimension",
                table: "MetricSnapshot",
                sql: "dimension_type IN ('NONE','PACKAGE','INDUSTRY','UNIT','EVENT_TYPE','OTHER') AND ((dimension_type = 'NONE' AND dimension_id IS NULL) OR (dimension_type <> 'NONE' AND dimension_id IS NOT NULL))");
        }
    }
}
