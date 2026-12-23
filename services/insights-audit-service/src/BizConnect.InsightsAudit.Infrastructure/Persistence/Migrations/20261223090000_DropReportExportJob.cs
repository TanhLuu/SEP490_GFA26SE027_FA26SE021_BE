using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <summary>Association report exports were removed: their job table goes with them. Down recreates it empty.</summary>
    public partial class DropReportExportJob : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ReportExportJob");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReportExportJob",
                columns: table => new
                {
                    report_export_job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_code = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    filter_json = table.Column<string>(type: "jsonb", nullable: false),
                    format = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    object_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    checksum_sha256 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportExportJob", x => x.report_export_job_id);
                    table.CheckConstraint("ck_report_format", "format = 'XLSX'");
                    table.CheckConstraint("ck_report_ready", "status <> 'READY' OR (object_key IS NOT NULL AND checksum_sha256 IS NOT NULL AND checksum_sha256 ~ '^[0-9a-f]{64}$' AND completed_at IS NOT NULL AND expires_at IS NOT NULL AND expires_at > completed_at)");
                    table.CheckConstraint("ck_report_status", "status IN ('QUEUED','PROCESSING','READY','FAILED','EXPIRED')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReportExportJob_status",
                table: "ReportExportJob",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_ReportExportJob_tenant_id_requested_by_account_id_requested~",
                table: "ReportExportJob",
                columns: new[] { "tenant_id", "requested_by_account_id", "requested_at" });

            // Same association isolation as every other table with a tenant column.
            migrationBuilder.Sql("""
                ALTER TABLE "ReportExportJob" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "ReportExportJob" FORCE ROW LEVEL SECURITY;
                CREATE POLICY bizconnect_tenant_isolation ON "ReportExportJob"
                    USING (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (coalesce(current_setting('app.tenant_scope', true), '') <> 'tenant' OR tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid);
                """);
        }
    }
}
