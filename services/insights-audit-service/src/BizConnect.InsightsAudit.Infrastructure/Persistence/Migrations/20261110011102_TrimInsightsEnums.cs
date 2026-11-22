using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrimInsightsEnums : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_snapshot_dimension",
                table: "MetricSnapshot");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inbox_status",
                table: "InboxMessage");

            migrationBuilder.AddCheckConstraint(
                name: "ck_snapshot_dimension",
                table: "MetricSnapshot",
                sql: "dimension_type IN ('NONE','PACKAGE','INDUSTRY') AND ((dimension_type = 'NONE' AND dimension_id IS NULL) OR (dimension_type <> 'NONE' AND dimension_id IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inbox_status",
                table: "InboxMessage",
                sql: "status IN ('PROCESSED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_snapshot_dimension",
                table: "MetricSnapshot");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inbox_status",
                table: "InboxMessage");

            migrationBuilder.AddCheckConstraint(
                name: "ck_snapshot_dimension",
                table: "MetricSnapshot",
                sql: "dimension_type IN ('NONE','PACKAGE','INDUSTRY','EVENT_TYPE','OTHER') AND ((dimension_type = 'NONE' AND dimension_id IS NULL) OR (dimension_type <> 'NONE' AND dimension_id IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inbox_status",
                table: "InboxMessage",
                sql: "status IN ('PENDING','PROCESSED','FAILED')");
        }
    }
}
