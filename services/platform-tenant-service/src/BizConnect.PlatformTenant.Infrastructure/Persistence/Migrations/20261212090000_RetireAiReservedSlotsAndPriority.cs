using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RetireAiReservedSlotsAndPriority : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Model admission keeps only AI_CONCURRENT_REQUESTS; server slots now belong to each AI provider.
            // Reserved slots and priority weights were never guaranteed (over-reservation was dropped silently).
            migrationBuilder.Sql("""
                DELETE FROM plan_version_quotas WHERE quota_id IN
                    (SELECT quota_id FROM quota_definitions WHERE code IN ('AI_RESERVED_SLOTS', 'AI_PRIORITY_WEIGHT'));
                DELETE FROM quota_definitions WHERE code IN ('AI_RESERVED_SLOTS', 'AI_PRIORITY_WEIGHT');
                UPDATE quota_definitions SET description = 'Số yêu cầu AI của hiệp hội được chạy cùng lúc trên một máy chủ model (1–16), không vượt số suất của máy chủ (cấu hình ở nhà cung cấp AI). Bỏ trống = 2. Yêu cầu vượt mức chờ lượt của chính hiệp hội.'
                WHERE code = 'AI_CONCURRENT_REQUESTS';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The removed plan limits had no effect beyond best-effort admission; they are not restored.
            migrationBuilder.Sql("""
                UPDATE quota_definitions SET description = 'Số yêu cầu AI của hiệp hội được chạy cùng lúc trên một máy chủ model (1–16). Bỏ trống = mặc định của máy chủ (2). Yêu cầu vượt mức chờ lượt của chính hiệp hội.'
                WHERE code = 'AI_CONCURRENT_REQUESTS';
                """);
        }
    }
}
