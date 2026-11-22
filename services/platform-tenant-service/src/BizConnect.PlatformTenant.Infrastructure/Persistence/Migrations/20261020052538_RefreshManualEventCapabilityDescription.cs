using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RefreshManualEventCapabilityDescription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Retire the historical default copy without replacing an administrator's custom description.
            migrationBuilder.Sql("""
                UPDATE feature_definitions
                SET description = 'Tạo, quản lý và công bố sự kiện; quản lý lịch trình và đăng ký tham gia.'
                WHERE code = 'EVENT_CREATION'
                  AND description = 'Tạo sự kiện thủ công hoặc xác nhận đề xuất AI.';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep the accurate description; a rollback must not advertise a retired capability.
        }
    }
}
