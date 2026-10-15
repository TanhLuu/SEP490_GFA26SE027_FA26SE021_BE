using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EngagementRiskPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "contributions",
                table: "EngagementRiskProjection",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "high_risk_notified_at",
                table: "EngagementRiskProjection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "policy_version",
                table: "EngagementRiskProjection",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "window_days",
                table: "EngagementRiskProjection",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EngagementRiskPolicy",
                columns: table => new
                {
                    engagement_risk_policy_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    window_days = table.Column<int>(type: "integer", nullable: false),
                    base_score = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    low_threshold = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    medium_threshold = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    expiring_within_days = table.Column<int>(type: "integer", nullable: false),
                    auto_analysis_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    analysis_interval_hours = table.Column<int>(type: "integer", nullable: false),
                    notify_on_high_risk = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    updated_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EngagementRiskPolicy", x => x.engagement_risk_policy_id);
                    table.CheckConstraint("ck_policy_interval", "analysis_interval_hours BETWEEN 1 AND 8760");
                    table.CheckConstraint("ck_policy_scores", "base_score BETWEEN 0 AND 100 AND low_threshold BETWEEN 0 AND 100 AND medium_threshold BETWEEN 0 AND low_threshold");
                    table.CheckConstraint("ck_policy_window", "window_days BETWEEN 1 AND 366 AND expiring_within_days BETWEEN 0 AND 366");
                });

            migrationBuilder.CreateTable(
                name: "EngagementSignalDefinition",
                columns: table => new
                {
                    engagement_signal_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    source_service = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EngagementSignalDefinition", x => x.engagement_signal_definition_id);
                    table.UniqueConstraint("AK_EngagementSignalDefinition_code", x => x.code);
                    table.CheckConstraint("ck_signal_code", "code ~ '^[A-Z][A-Z0-9_]{1,63}$'");
                    table.CheckConstraint("ck_signal_direction", "direction IN ('POSITIVE','NEGATIVE')");
                    table.CheckConstraint("ck_signal_source", "source_service IN ('company-membership-service','community-event-service','iam-service','b2b-networking-service','billing-payment-service')");
                    table.CheckConstraint("ck_signal_status", "status IN ('ACTIVE','INACTIVE')");
                });

            migrationBuilder.CreateTable(
                name: "EngagementRiskPolicyWeight",
                columns: table => new
                {
                    engagement_risk_policy_id = table.Column<Guid>(type: "uuid", nullable: false),
                    signal_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    weight = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    cap = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EngagementRiskPolicyWeight", x => new { x.engagement_risk_policy_id, x.signal_code });
                    table.CheckConstraint("ck_weight_values", "weight BETWEEN 0 AND 100 AND cap > 0 AND cap <= 1000000");
                    table.ForeignKey(
                        name: "FK_EngagementRiskPolicyWeight_EngagementRiskPolicy_engagement_~",
                        column: x => x.engagement_risk_policy_id,
                        principalTable: "EngagementRiskPolicy",
                        principalColumn: "engagement_risk_policy_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EngagementRiskPolicyWeight_EngagementSignalDefinition_signa~",
                        column: x => x.signal_code,
                        principalTable: "EngagementSignalDefinition",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "EngagementRiskPolicy",
                columns: new[] { "engagement_risk_policy_id", "analysis_interval_hours", "auto_analysis_enabled", "base_score", "expiring_within_days", "low_threshold", "medium_threshold", "notify_on_high_risk", "tenant_id", "updated_at", "updated_by_account_id", "version", "window_days" },
                values: new object[] { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), 24, true, 0m, 30, 70m, 40m, true, null, new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 1L, 30 });

            migrationBuilder.InsertData(
                table: "EngagementSignalDefinition",
                columns: new[] { "engagement_signal_definition_id", "code", "created_at", "description", "direction", "display_order", "name", "source_service", "status", "updated_at", "version" },
                values: new object[,]
                {
                    { new Guid("0483d1e1-8bf7-6319-4439-1663d1901f21"), "INVOICES_OVERDUE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số hóa đơn hội viên đang quá hạn chưa thanh toán.", "NEGATIVE", 140, "Hóa đơn quá hạn", "billing-payment-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("12466ee4-747d-5e54-ed87-78ea0243331b"), "B2B_MESSAGES_SENT", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số tin nhắn doanh nghiệp đã gửi cho đối tác.", "POSITIVE", 100, "Tin nhắn B2B đã gửi", "b2b-networking-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("43f9a840-b337-c033-f66b-92e2a4d2f127"), "EVENTS_ATTENDED", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số sự kiện khác nhau đã điểm danh trong kỳ.", "POSITIVE", 30, "Tham dự sự kiện", "community-event-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("4d0b2f08-4c63-1502-f317-b448e6be9317"), "MEMBERSHIP_EXPIRING", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Gói hết hạn trong số ngày cấu hình mà chưa có kỳ tiếp theo đã thanh toán.", "NEGATIVE", 20, "Gói sắp hết hạn chưa gia hạn", "company-membership-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("5302bb17-4f12-9561-9b15-53c7b0c1b59c"), "INVOICES_PAID_ON_TIME", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số hóa đơn hội viên thanh toán trước hạn trong kỳ.", "POSITIVE", 120, "Thanh toán đúng hạn", "billing-payment-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("69ccbb61-7549-ab04-c10b-cf76a87ad5f0"), "B2B_CONNECTION_REQUESTS", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số yêu cầu kết nối doanh nghiệp đã gửi.", "POSITIVE", 80, "Gửi yêu cầu kết nối B2B", "b2b-networking-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("79ca878b-5133-a247-edc9-982cf8b969c0"), "MEMBERSHIP_ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Hội viên có gói còn hiệu lực tại thời điểm phân tích.", "POSITIVE", 10, "Hội viên đang hoạt động", "company-membership-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("82a5577d-fcf3-dcce-e9d0-4481b35980ea"), "EVENT_REGISTRATIONS", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số sự kiện đã đăng ký (không tính đăng ký đã hủy).", "POSITIVE", 40, "Đăng ký sự kiện", "community-event-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("9bbc403c-1705-ffc7-d284-bae171f13362"), "B2B_MEETINGS_HELD", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số lịch hẹn đã xác nhận hoặc hoàn thành trong kỳ.", "POSITIVE", 110, "Lịch hẹn B2B", "b2b-networking-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("a420cb41-919f-f233-aa8f-a7deb938ef90"), "B2B_CONNECTIONS_MADE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số kết nối được chấp nhận trong kỳ.", "POSITIVE", 90, "Kết nối B2B thành công", "b2b-networking-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("af7cd118-dc40-cb86-bad7-178a8d69c2c4"), "EVENT_NO_SHOWS", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Đăng ký đã xác nhận cho sự kiện đã kết thúc nhưng không điểm danh.", "NEGATIVE", 50, "Đăng ký nhưng vắng mặt", "community-event-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("d3271758-0f7f-9f7f-d96e-4f4e4252c251"), "SURVEYS_RESPONDED", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số khảo sát không ẩn danh đã trả lời.", "POSITIVE", 60, "Trả lời khảo sát", "community-event-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("db395be3-d6dc-7208-be1b-725769511f68"), "INVOICES_PAID_LATE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Số hóa đơn hội viên thanh toán sau hạn trong kỳ.", "NEGATIVE", 130, "Thanh toán trễ hạn", "billing-payment-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L },
                    { new Guid("f1119e28-55b3-716b-cf0e-6521bd752678"), "OWNER_SIGNED_IN", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Có ít nhất một tài khoản chủ doanh nghiệp đăng nhập trong kỳ.", "POSITIVE", 70, "Chủ doanh nghiệp đăng nhập", "iam-service", "ACTIVE", new DateTimeOffset(new DateTime(2026, 10, 14, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1L }
                });

            migrationBuilder.InsertData(
                table: "EngagementRiskPolicyWeight",
                columns: new[] { "engagement_risk_policy_id", "signal_code", "cap", "weight" },
                values: new object[,]
                {
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "B2B_CONNECTION_REQUESTS", 3m, 3m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "B2B_CONNECTIONS_MADE", 2m, 5m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "B2B_MEETINGS_HELD", 2m, 5m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "B2B_MESSAGES_SENT", 10m, 1m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "EVENT_NO_SHOWS", 2m, 5m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "EVENT_REGISTRATIONS", 3m, 3m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "EVENTS_ATTENDED", 3m, 10m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "INVOICES_OVERDUE", 2m, 15m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "INVOICES_PAID_LATE", 2m, 5m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "INVOICES_PAID_ON_TIME", 1m, 5m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "MEMBERSHIP_ACTIVE", 1m, 15m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "MEMBERSHIP_EXPIRING", 1m, 10m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "OWNER_SIGNED_IN", 1m, 10m },
                    { new Guid("6f1c2b7e-3d4a-4e59-9a8b-1c2d3e4f5a60"), "SURVEYS_RESPONDED", 2m, 5m }
                });

            migrationBuilder.CreateIndex(
                name: "IX_EngagementRiskPolicy_tenant_id",
                table: "EngagementRiskPolicy",
                column: "tenant_id",
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_EngagementRiskPolicyWeight_signal_code",
                table: "EngagementRiskPolicyWeight",
                column: "signal_code");

            migrationBuilder.CreateIndex(
                name: "IX_EngagementSignalDefinition_code",
                table: "EngagementSignalDefinition",
                column: "code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EngagementRiskPolicyWeight");

            migrationBuilder.DropTable(
                name: "EngagementRiskPolicy");

            migrationBuilder.DropTable(
                name: "EngagementSignalDefinition");

            migrationBuilder.DropColumn(
                name: "contributions",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "high_risk_notified_at",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "policy_version",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "window_days",
                table: "EngagementRiskProjection");
        }
    }
}
