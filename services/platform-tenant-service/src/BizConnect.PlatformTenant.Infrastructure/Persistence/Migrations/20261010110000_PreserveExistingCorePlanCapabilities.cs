using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PlatformTenantDbContext))]
[Migration("20261010110000_PreserveExistingCorePlanCapabilities")]
public sealed class PreserveExistingCorePlanCapabilities : Migration
{
    // Data-only: existing subscriptions previously had implicit membership/event creation rights.
    // Make those rights explicit before quota policies begin checking the corresponding capability.
    internal const string BackfillSql = """
        INSERT INTO feature_definitions (feature_id, code, name, description, status)
        VALUES ('a2000000-0000-4000-8000-000000000001', 'MEMBERSHIP_ACTIVATION', 'Kích hoạt hội viên', 'Duyệt và kích hoạt lại hội viên.', 'ACTIVE'),
               ('a2000000-0000-4000-8000-000000000002', 'EVENT_CREATION', 'Tạo sự kiện', 'Tạo sự kiện thủ công hoặc xác nhận đề xuất AI.', 'ACTIVE')
        ON CONFLICT (code) DO NOTHING;
        INSERT INTO plan_version_features (plan_version_id, feature_id)
        SELECT v.plan_version_id, f.feature_id FROM plan_versions v CROSS JOIN feature_definitions f
        WHERE f.code IN ('MEMBERSHIP_ACTIVATION', 'EVENT_CREATION')
        ON CONFLICT (plan_version_id, feature_id) DO NOTHING;
        """;

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(BackfillSql);

    // Removing a purchased capability on downgrade would revoke historical rights.
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("This rights-preserving data migration cannot be reversed safely.");
}
