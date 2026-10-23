using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <summary>Reports are association-scoped: removes the platform-wide counters (now read live from Platform),
    /// platform report exports and write-only metric catalog columns. Down restores the columns, not the removed rows.</summary>
    public partial class TrimPlatformReporting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "MetricSnapshot" WHERE tenant_id IS NULL
                    OR metric_definition_id IN (SELECT metric_definition_id FROM "MetricDefinition"
                        WHERE code IN ('TENANTS_TOTAL', 'TENANTS_ACTIVE', 'SUBSCRIPTIONS_ACTIVE'));
                DELETE FROM "MetricDefinition" WHERE code IN ('TENANTS_TOTAL', 'TENANTS_ACTIVE', 'SUBSCRIPTIONS_ACTIVE');
                DELETE FROM "ReportExportJob" WHERE tenant_id IS NULL;
                """);

            migrationBuilder.DropColumn(
                name: "domain",
                table: "MetricDefinition");

            migrationBuilder.DropColumn(
                name: "name",
                table: "MetricDefinition");

            migrationBuilder.DropColumn(
                name: "status",
                table: "MetricDefinition");

            migrationBuilder.AlterColumn<Guid>(
                name: "tenant_id",
                table: "ReportExportJob",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "tenant_id",
                table: "MetricSnapshot",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "tenant_id",
                table: "ReportExportJob",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "tenant_id",
                table: "MetricSnapshot",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "domain",
                table: "MetricDefinition",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "name",
                table: "MetricDefinition",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "MetricDefinition",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE "MetricDefinition" SET name = code, status = 'ACTIVE',
                    domain = CASE WHEN code LIKE 'MEMBERSHIP%' THEN 'MEMBERSHIP'
                                  WHEN code IN ('BUSINESS_NEEDS', 'CONNECTIONS', 'MEETINGS') THEN 'NETWORKING'
                                  WHEN code LIKE 'INVOICE%' OR code LIKE 'PAYMENT%' THEN 'PAYMENT'
                                  ELSE 'EVENT' END;
                """);
        }
    }
}
