using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Staff administration, the audit log and the exports are reserved to Super Admin and Association Admin.
    /// Association roles that still list them could not be granted or reinstated, so the mappings are removed.
    /// </summary>
    [DbContext(typeof(IAMDbContext))]
    [Migration("20261201150000_ReserveAdministratorPermissions")]
    public partial class ReserveAdministratorPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM role_permission rp
                USING role r, permission p
                WHERE rp.role_id = r.role_id AND rp.permission_id = p.permission_id AND r.role_type = 'CUSTOM'
                  AND p.code IN ('iam.permissions.read', 'iam.roles.read', 'iam.roles.manage', 'iam.role_permissions.manage',
                                 'iam.role_assignments.read', 'iam.role_assignments.manage', 'INSIGHTS_AUDIT_READ', 'INSIGHTS_EXPORT');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The removed mappings granted nothing; there is nothing to restore.
        }
    }
}
