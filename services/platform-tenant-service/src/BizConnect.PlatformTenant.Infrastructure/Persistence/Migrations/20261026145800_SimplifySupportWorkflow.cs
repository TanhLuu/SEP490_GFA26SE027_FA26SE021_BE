using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SimplifySupportWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Move retired information into immutable conversation history before dropping it.
            // History entries are split to respect the 8,000-character message limit.
            migrationBuilder.Sql("""
                WITH legacy AS (
                    SELECT support_request_id,
                        'Thông tin của luồng hỗ trợ cũ: ' || jsonb_strip_nulls(jsonb_build_object(
                            'category', category, 'status', status, 'relatedObjectId', related_object_id,
                            'sourceScreen', source_screen, 'occurredAt', occurred_at,
                            'autoCloseAt', auto_close_at, 'reminderSentAt', reminder_sent_at,
                            'closedAt', closed_at, 'closedByAccountId', closed_by_account_id,
                            'closureReason', closure_reason))::text AS body
                    FROM support_requests
                )
                INSERT INTO support_messages (message_id, support_request_id, author_role, kind, body, created_at)
                SELECT gen_random_uuid(), support_request_id, 'SYSTEM', 'LEGACY_METADATA',
                    substring(body FROM (part-1)*7000+1 FOR 7000), now()
                FROM legacy CROSS JOIN LATERAL generate_series(1, greatest(1, ceil(length(body)/7000.0)::integer)) part;

                WITH legacy AS (
                    SELECT support_request_id, 'Quyền hỗ trợ của luồng cũ đã được ngừng sử dụng: ' || to_jsonb(g)::text AS body
                    FROM support_access_grants g
                )
                INSERT INTO support_messages (message_id, support_request_id, author_role, kind, body, created_at)
                SELECT gen_random_uuid(), support_request_id, 'SYSTEM', 'LEGACY_ACCESS',
                    substring(body FROM (part-1)*7000+1 FOR 7000), now()
                FROM legacy CROSS JOIN LATERAL generate_series(1, greatest(1, ceil(length(body)/7000.0)::integer)) part;

                UPDATE support_requests SET
                    resolution_text = CASE
                        WHEN status = 'CANCELLED' THEN coalesce(resolution_text, 'Yêu cầu đã được người gửi hủy theo luồng cũ. Xem lịch sử để biết chi tiết.')
                        WHEN status = 'CLOSED' THEN coalesce(resolution_text, 'Yêu cầu đã được đóng theo luồng cũ. Xem lịch sử để biết chi tiết.')
                        ELSE resolution_text END,
                    resolved_at = CASE WHEN status = 'CLOSED' THEN coalesce(resolved_at, closed_at) ELSE resolved_at END,
                    status = CASE WHEN status = 'WAITING_FOR_AA' THEN 'IN_PROGRESS'
                        WHEN status IN ('CLOSED', 'CANCELLED') THEN 'RESOLVED' ELSE status END,
                    version = version + 1;

                UPDATE outbox_messages notice SET status = 'PUBLISHED', published_at = now(),
                    claim_token = NULL, lease_until = NULL, next_attempt_at = NULL, last_error = NULL
                WHERE notice.event_type = 'platform.support.notification.v1'
                    AND notice.status IN ('PENDING', 'FAILED')
                    AND EXISTS (SELECT 1 FROM support_messages message
                        WHERE message.message_id::text = coalesce(notice.payload->>'MessageId', notice.payload->>'messageId')
                            AND message.kind IN ('REMINDER', 'AUTO_CLOSED'));
                """);

            migrationBuilder.DropTable(
                name: "support_access_grants");

            migrationBuilder.DropIndex(
                name: "IX_support_requests_status_auto_close_at",
                table: "support_requests");

            migrationBuilder.DropCheckConstraint(
                name: "ck_support_requests_category_route",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "auto_close_at",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "category",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "closed_at",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "closed_by_account_id",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "closure_reason",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "occurred_at",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "related_object_id",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "reminder_sent_at",
                table: "support_requests");

            migrationBuilder.DropColumn(
                name: "source_screen",
                table: "support_requests");

            migrationBuilder.AddCheckConstraint(
                name: "ck_support_requests_status",
                table: "support_requests",
                sql: "status IN ('OPEN','IN_PROGRESS','RESOLVED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Support simplification cannot be safely rolled back. Restore the pre-migration backup to return to the previous workflow.");
        }
    }
}
