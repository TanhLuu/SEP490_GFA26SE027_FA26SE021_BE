using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations;

/// <summary>Data-only RBAC upgrade. Association feature selections and all business tables are preserved.</summary>
[DbContext(typeof(IAMDbContext))]
[Migration("20261104120000_RestrictTenantFeatureConfigurationToPlatform")]
public sealed class RestrictTenantFeatureConfigurationToPlatform : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        SELECT pg_advisory_xact_lock(194732815, 5);
        DELETE FROM role_permission rp USING permission p
        WHERE rp.permission_id = p.permission_id AND p.code = 'TENANT_FEATURE_CONFIGURE'
          AND NOT EXISTS (SELECT 1 FROM role r WHERE r.role_id = rp.role_id
            AND r.code = 'SUPER_ADMIN' AND r.role_type = 'SYSTEM'
            AND r.owner_scope_type = 'PLATFORM' AND r.owner_scope_id IS NULL);
        DELETE FROM permission_scope ps USING permission p
        WHERE ps.permission_id = p.permission_id AND p.code = 'TENANT_FEATURE_CONFIGURE'
          AND ps.scope_type <> 'PLATFORM';
        UPDATE permission SET is_custom_assignable = false,
          name = 'Quản lý tính năng từng hiệp hội',
          description = 'SA bật hoặc tắt tính năng trong phạm vi gói của từng hiệp hội.'
        WHERE code = 'TENANT_FEATURE_CONFIGURE';
        INSERT INTO permission_scope (permission_id, scope_type)
        SELECT permission_id, 'PLATFORM' FROM permission WHERE code = 'TENANT_FEATURE_CONFIGURE'
        ON CONFLICT DO NOTHING;
        INSERT INTO role_permission (role_id, permission_id, granted_at)
        SELECT r.role_id, p.permission_id, CURRENT_TIMESTAMP FROM role r CROSS JOIN permission p
        WHERE p.code = 'TENANT_FEATURE_CONFIGURE' AND r.code = 'SUPER_ADMIN'
          AND r.role_type = 'SYSTEM' AND r.owner_scope_type = 'PLATFORM' AND r.owner_scope_id IS NULL
        ON CONFLICT DO NOTHING;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Rollback must not restore association authority over platform feature control.");
}
