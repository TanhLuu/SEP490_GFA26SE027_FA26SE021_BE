using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ActivityEngagementScoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "ck_weight_values", table: "EngagementRiskPolicyWeight");
            migrationBuilder.DropCheckConstraint(
                name: "ck_signal_direction",
                table: "EngagementSignalDefinition");

            migrationBuilder.DropCheckConstraint(
                name: "ck_signal_source",
                table: "EngagementSignalDefinition");

            migrationBuilder.DropCheckConstraint(
                name: "ck_risk_level",
                table: "EngagementRiskProjection");

            migrationBuilder.DropCheckConstraint(
                name: "ck_policy_scores",
                table: "EngagementRiskPolicy");

            migrationBuilder.DropCheckConstraint(
                name: "ck_policy_window",
                table: "EngagementRiskPolicy");

            // Remove retired weights in tenant overrides before deleting their referenced definitions.
            migrationBuilder.Sql("""
                DELETE FROM "EngagementRiskPolicyWeight" WHERE signal_code NOT IN ('OWNER_SIGNED_IN','EVENTS_ATTENDED','COMMUNITY_PARTICIPATIONS','B2B_POSTS_PUBLISHED','B2B_CONNECTIONS_MADE');
                DELETE FROM "EngagementSignalDefinition" WHERE code NOT IN ('OWNER_SIGNED_IN','EVENTS_ATTENDED','COMMUNITY_PARTICIPATIONS','B2B_POSTS_PUBLISHED','B2B_CONNECTIONS_MADE');
                """);

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "B2B_CONNECTION_REQUESTS" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "B2B_MEETINGS_HELD" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "B2B_MESSAGES_SENT" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "EVENT_NO_SHOWS" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "EVENT_REGISTRATIONS" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "INVOICES_OVERDUE" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "INVOICES_PAID_LATE" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "INVOICES_PAID_ON_TIME" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "MEMBERSHIP_ACTIVE" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "MEMBERSHIP_EXPIRING" });

            migrationBuilder.DeleteData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "SURVEYS_RESPONDED" });

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("0483d1e1-8bf7-6319-4439-1663d1901f21"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("12466ee4-747d-5e54-ed87-78ea0243331b"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("4d0b2f08-4c63-1502-f317-b448e6be9317"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("5302bb17-4f12-9561-9b15-53c7b0c1b59c"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("69ccbb61-7549-ab04-c10b-cf76a87ad5f0"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("79ca878b-5133-a247-edc9-982cf8b969c0"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("82a5577d-fcf3-dcce-e9d0-4481b35980ea"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("9bbc403c-1705-ffc7-d284-bae171f13362"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("af7cd118-dc40-cb86-bad7-178a8d69c2c4"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("d3271758-0f7f-9f7f-d96e-4f4e4252c251"));

            migrationBuilder.DeleteData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("db395be3-d6dc-7208-be1b-725769511f68"));

            migrationBuilder.AlterColumn<decimal>(
                name: "score",
                table: "EngagementRiskProjection",
                type: "numeric(10,4)",
                precision: 10,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(10,4)",
                oldPrecision: 10,
                oldScale: 4);

            migrationBuilder.AddColumn<decimal>(
                name: "available_points",
                table: "EngagementRiskProjection",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "membership_ends_at",
                table: "EngagementRiskProjection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "renewal_status",
                table: "EngagementRiskProjection",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "NONE");

            migrationBuilder.AddColumn<bool>(
                name: "renewed",
                table: "EngagementRiskProjection",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "B2B_CONNECTIONS_MADE" },
                columns: new[] { "cap", "weight" },
                values: new object[] { 3m, 10m });

            migrationBuilder.UpdateData(
                table: "EngagementRiskPolicyWeight",
                keyColumns: new[] { "engagement_risk_policy_id", "signal_code" },
                keyValues: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "OWNER_SIGNED_IN" },
                column: "weight",
                value: 15m);

            migrationBuilder.UpdateData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("43f9a840-b337-c033-f66b-92e2a4d2f127"),
                columns: new[] { "description", "display_order", "name" },
                values: new object[] { "Số sự kiện khác nhau của hiệp hội đã điểm danh trong kỳ.", 20, "Check-in sự kiện" });

            migrationBuilder.UpdateData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("a420cb41-919f-f233-aa8f-a7deb938ef90"),
                columns: new[] { "description", "display_order" },
                values: new object[] { "Số kết nối được chấp nhận trong kỳ và có phạm vi hiệp hội; chỉ lấy số lượng.", 50 });

            migrationBuilder.UpdateData(
                table: "EngagementSignalDefinition",
                keyColumn: "engagement_signal_definition_id",
                keyValue: new Guid("f1119e28-55b3-716b-cf0e-6521bd752678"),
                columns: new[] { "description", "display_order", "name" },
                values: new object[] { "Có tài khoản chủ doanh nghiệp đăng nhập thành công trong kỳ; đây là hoạt động toàn nền tảng.", 10, "Đăng nhập ứng dụng" });

            migrationBuilder.InsertData(
                table: "EngagementSignalDefinition",
                columns: new[] { "engagement_signal_definition_id", "code", "created_at", "description", "direction", "display_order", "name", "source_service", "status", "updated_at", "version" },
                values: new object[,]
                {
                    { new Guid("27696833-1ffa-9578-5207-f4ce78b9ea46"), "COMMUNITY_PARTICIPATIONS", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số khảo sát không ẩn danh và phiên biểu quyết đã tham gia; không lấy nội dung câu trả lời hoặc lá phiếu.", "POSITIVE", 30, "Khảo sát và biểu quyết", "community-event-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("bcfffff9-35fc-da15-169d-b91a63cf6e08"), "B2B_POSTS_PUBLISHED", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số bài Muốn Mua/Muốn Bán đăng lần đầu trong kỳ và có phạm vi hiệp hội; không tính bản nháp hoặc bài riêng tư.", "POSITIVE", 40, "Đăng bài B2B", "b2b-networking-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L }
                });

            migrationBuilder.InsertData(
                table: "EngagementRiskPolicyWeight",
                columns: new[] { "engagement_risk_policy_id", "signal_code", "cap", "weight" },
                values: new object[,]
                {
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "B2B_POSTS_PUBLISHED", 3m, 5m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "COMMUNITY_PARTICIPATIONS", 2m, 5m }
                });

            // All associations adopt the five approved criteria. Scheduling and renewal horizons are retained.
            migrationBuilder.Sql("""
                UPDATE "EngagementRiskPolicy"
                   SET window_days=30, base_score=0, version=version+1, updated_at=now();
                INSERT INTO "EngagementRiskPolicyWeight" (engagement_risk_policy_id,signal_code,weight,cap)
                SELECT p.engagement_risk_policy_id,s.code,s.weight,s.cap FROM "EngagementRiskPolicy" p
                CROSS JOIN (VALUES ('OWNER_SIGNED_IN',15,1),('EVENTS_ATTENDED',10,3),
                    ('COMMUNITY_PARTICIPATIONS',5,2),('B2B_POSTS_PUBLISHED',5,3),('B2B_CONNECTIONS_MADE',10,3)) s(code,weight,cap)
                ON CONFLICT (engagement_risk_policy_id,signal_code) DO UPDATE SET weight=EXCLUDED.weight,cap=EXCLUDED.cap;
                UPDATE "EngagementRiskProjection" SET score=NULL,risk_level='UNKNOWN',available_points=0,
                    contributions=NULL,policy_version=NULL,high_risk_notified_at=NULL,
                    explanation_summary='Quy tắc đánh giá đã thay đổi. Cần tính lại điểm hoạt động.',updated_at=now();
                """);

            migrationBuilder.AddCheckConstraint(name: "ck_weight_values", table: "EngagementRiskPolicyWeight", sql: "weight BETWEEN 0 AND 100 AND cap >= 1 AND cap <= 1000000 AND cap = trunc(cap)");
            migrationBuilder.AddCheckConstraint(
                name: "ck_signal_direction",
                table: "EngagementSignalDefinition",
                sql: "direction = 'POSITIVE'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_signal_source",
                table: "EngagementSignalDefinition",
                sql: "source_service IN ('community-event-service','iam-service','b2b-networking-service')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_risk_level",
                table: "EngagementRiskProjection",
                sql: "(score IS NULL AND risk_level = 'UNKNOWN') OR (score BETWEEN 0 AND 100 AND score IS NOT NULL AND risk_level IN ('LOW','MEDIUM','HIGH'))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_policy_scores",
                table: "EngagementRiskPolicy",
                sql: "base_score = 0 AND low_threshold BETWEEN 0 AND 100 AND medium_threshold BETWEEN 0 AND low_threshold");

            migrationBuilder.AddCheckConstraint(
                name: "ck_policy_window",
                table: "EngagementRiskPolicy",
                sql: "window_days = 30 AND expiring_within_days BETWEEN 0 AND 366");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Retired scoring policies cannot be restored without fabricating historical scores.");
    }
}
