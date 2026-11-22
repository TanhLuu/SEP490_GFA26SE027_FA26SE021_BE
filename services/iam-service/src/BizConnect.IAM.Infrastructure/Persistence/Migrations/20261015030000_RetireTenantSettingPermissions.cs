using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations;

/// <summary>The free-form tenant key/value settings were removed; only feature preferences remain (TENANT_FEATURE_*).</summary>
[DbContext(typeof(IAMDbContext))]
[Migration("20261015030000_RetireTenantSettingPermissions")]
public sealed class RetireTenantSettingPermissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DELETE FROM role_permission WHERE permission_id IN
            (SELECT permission_id FROM permission WHERE code IN ('TENANT_SETTING_READ', 'TENANT_SETTING_UPDATE'));
        DELETE FROM permission_scope WHERE permission_id IN
            (SELECT permission_id FROM permission WHERE code IN ('TENANT_SETTING_READ', 'TENANT_SETTING_UPDATE'));
        DELETE FROM permission WHERE code IN ('TENANT_SETTING_READ', 'TENANT_SETTING_UPDATE');
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Retired tenant setting permissions must not be restored by rollback.");
}
