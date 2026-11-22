using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReportExportFeatureExcelOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Reports are exported as Excel only; the catalog text no longer offers CSV or PDF.
            migrationBuilder.Sql("""
                UPDATE feature_definitions SET description = 'Xuất báo cáo Excel theo quyền đọc dữ liệu.'
                WHERE code = 'REPORT_EXPORT' AND description = 'Xuất báo cáo CSV, Excel và PDF theo quyền đọc dữ liệu.';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE feature_definitions SET description = 'Xuất báo cáo CSV, Excel và PDF theo quyền đọc dữ liệu.'
                WHERE code = 'REPORT_EXPORT' AND description = 'Xuất báo cáo Excel theo quyền đọc dữ liệu.';
                """);
        }
    }
}
