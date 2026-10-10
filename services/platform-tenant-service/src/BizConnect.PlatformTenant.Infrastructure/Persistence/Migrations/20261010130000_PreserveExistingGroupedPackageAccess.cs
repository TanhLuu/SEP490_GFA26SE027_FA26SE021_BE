using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PlatformTenantDbContext))]
[Migration("20261010130000_PreserveExistingGroupedPackageAccess")]
public sealed class PreserveExistingGroupedPackageAccess : Migration
{
    // These modules were not package-gated previously. Preserve that implicit access
    // on historical versions; only newly saved versions select the new optional groups.
    internal const string BackfillSql = """
        INSERT INTO feature_definitions (feature_id, code, name, description, status)
        VALUES ('a3000000-0000-4000-8000-000000000001', 'SURVEYS', 'Khảo sát hội viên', 'Khảo sát và kết quả theo quyền và đối tượng tham gia.', 'ACTIVE'),
               ('a3000000-0000-4000-8000-000000000002', 'B2B_NETWORKING', 'Xúc tiến và kết nối B2B', 'Nhu cầu, cơ hội, giới thiệu, kết nối, chat, lịch hẹn và kết quả hợp tác.', 'ACTIVE'),
               ('a3000000-0000-4000-8000-000000000003', 'ADVANCED_ANALYTICS', 'Phân tích nâng cao', 'Báo cáo tổng hợp và phân tích mức độ tham gia hội viên.', 'ACTIVE'),
               ('a3000000-0000-4000-8000-000000000004', 'REPORT_EXPORT', 'Xuất báo cáo', 'Xuất báo cáo CSV, Excel và PDF theo quyền đọc dữ liệu.', 'ACTIVE')
        ON CONFLICT (code) DO NOTHING;
        INSERT INTO plan_version_features (plan_version_id, feature_id)
        SELECT v.plan_version_id, f.feature_id FROM plan_versions v CROSS JOIN feature_definitions f
        WHERE f.code IN ('SURVEYS', 'B2B_NETWORKING', 'ADVANCED_ANALYTICS', 'REPORT_EXPORT')
        ON CONFLICT (plan_version_id, feature_id) DO NOTHING;
        """;
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(BackfillSql);
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Removing historical module access is not a safe downgrade.");
}
