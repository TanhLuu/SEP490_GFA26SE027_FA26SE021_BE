using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceAiTokenQuotasWithUsageAllowances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tenant_usage_snapshots");
            migrationBuilder.Sql("""
                DELETE FROM plan_version_quotas WHERE quota_id IN (SELECT quota_id FROM quota_definitions WHERE code IN ('AI_TOKENS_PER_DAY','AI_TOKENS_PER_MONTH'));
                DELETE FROM quota_definitions WHERE code IN ('AI_TOKENS_PER_DAY','AI_TOKENS_PER_MONTH');
                INSERT INTO quota_definitions (quota_id, code, name, unit, description) VALUES (gen_random_uuid(), 'AI_QUESTIONS_PER_MEMBER_MONTH', 'Lượt hỏi AI tư vấn mỗi hội viên/tháng', 'lượt/hội viên/tháng', 'AA chia cho gói hội viên không vượt mức này. 0 = tắt chatbox.') ON CONFLICT (code) DO NOTHING;
                INSERT INTO quota_definitions (quota_id, code, name, unit, description) VALUES (gen_random_uuid(), 'AI_ANALYSES_PER_MONTH', 'Lượt AI phân tích của hiệp hội/tháng', 'lượt/tháng', '0 = tắt.') ON CONFLICT (code) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Structural rollback: backup restore is required to recover removed historical values.
            migrationBuilder.Sql("""
                DELETE FROM plan_version_quotas WHERE quota_id IN (SELECT quota_id FROM quota_definitions WHERE code IN ('AI_QUESTIONS_PER_MEMBER_MONTH','AI_ANALYSES_PER_MONTH'));
                DELETE FROM quota_definitions WHERE code IN ('AI_QUESTIONS_PER_MEMBER_MONTH','AI_ANALYSES_PER_MONTH');
                INSERT INTO quota_definitions (quota_id, code, name, unit) VALUES
                (gen_random_uuid(), 'AI_TOKENS_PER_DAY', 'Token AI mỗi ngày', 'token/ngày'),
                (gen_random_uuid(), 'AI_TOKENS_PER_MONTH', 'Token AI mỗi tháng', 'token/tháng')
                ON CONFLICT (code) DO NOTHING;
                """);
            migrationBuilder.CreateTable(
                name: "tenant_usage_snapshots",
                columns: table => new
                {
                    usage_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quota_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    captured_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    period_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usage_value = table.Column<decimal>(type: "numeric(20,4)", precision: 20, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_usage_snapshots", x => x.usage_snapshot_id);
                    table.ForeignKey(
                        name: "FK_tenant_usage_snapshots_quota_definitions_quota_id",
                        column: x => x.quota_id,
                        principalTable: "quota_definitions",
                        principalColumn: "quota_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tenant_usage_snapshots_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "tenant_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tenant_usage_snapshots_quota_id",
                table: "tenant_usage_snapshots",
                column: "quota_id");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_usage_snapshots_tenant_quota_period_end",
                table: "tenant_usage_snapshots",
                columns: new[] { "tenant_id", "quota_id", "period_end" });
        }
    }
}
