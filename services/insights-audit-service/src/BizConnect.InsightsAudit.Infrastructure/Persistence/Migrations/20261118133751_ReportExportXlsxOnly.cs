using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReportExportXlsxOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Exports are Excel workbooks only; earlier CSV/PDF jobs (temporary files) leave the history.
            migrationBuilder.Sql("DELETE FROM \"ReportExportJob\" WHERE format <> 'XLSX';");
            migrationBuilder.Sql("DELETE FROM \"AuditExportJob\" WHERE object_key LIKE '%.csv';");

            migrationBuilder.DropCheckConstraint(
                name: "ck_report_format",
                table: "ReportExportJob");

            migrationBuilder.AddCheckConstraint(
                name: "ck_report_format",
                table: "ReportExportJob",
                sql: "format = 'XLSX'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_report_format",
                table: "ReportExportJob");

            migrationBuilder.AddCheckConstraint(
                name: "ck_report_format",
                table: "ReportExportJob",
                sql: "format IN ('CSV','XLSX','PDF')");
        }
    }
}
