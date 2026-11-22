using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OneActiveRoleAssociationRbac : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Do not choose a winning assignment or rewrite account history during deployment.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM account_role_assignment WHERE status = 'ACTIVE' GROUP BY account_id HAVING count(*) > 1)
                    OR EXISTS (SELECT 1 FROM role WHERE role_type = 'CUSTOM' AND owner_scope_type <> 'TENANT')
                    OR EXISTS (SELECT 1 FROM access_invitation WHERE target_scope_type = 'COMPANY') THEN
                    RAISE EXCEPTION 'RBAC migration blocked: reconcile active assignments, custom owners or Company invitations explicitly';
                  END IF;
                END $$;
                """);
            migrationBuilder.DropCheckConstraint(
                name: "ck_role_structure_1",
                table: "role");

            migrationBuilder.DropCheckConstraint(
                name: "ck_access_invitation_target_scope_type",
                table: "access_invitation");

            migrationBuilder.AddCheckConstraint(
                name: "ck_role_structure_1",
                table: "role",
                sql: "(role_type = 'SYSTEM' AND owner_scope_type = 'PLATFORM' AND owner_scope_id IS NULL) OR (role_type = 'CUSTOM' AND owner_scope_type = 'TENANT' AND owner_scope_id IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ux_account_role_assignment_one_active",
                table: "account_role_assignment",
                column: "account_id",
                unique: true,
                filter: "status = 'ACTIVE'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_access_invitation_target_scope_type",
                table: "access_invitation",
                sql: "target_scope_type IN ('TENANT', 'UNIT')");
            // Version the canonical catalog here; startup still refuses unexpected catalog corruption.
            migrationBuilder.Sql("""
                DELETE FROM role_permission rp USING role r, permission p
                WHERE rp.role_id = r.role_id AND rp.permission_id = p.permission_id
                  AND r.code = 'BUSINESS_OWNER' AND r.role_type = 'SYSTEM' AND r.owner_scope_type = 'PLATFORM'
                  AND p.service_name = 'IAM' AND p.code IN
                    ('iam.roles.manage','iam.role_permissions.manage','iam.role_assignments.manage','iam.access_invitations.read','iam.access_invitations.manage');
                DELETE FROM permission_scope ps USING permission p
                WHERE ps.permission_id = p.permission_id AND ps.scope_type = 'COMPANY' AND p.service_name = 'IAM'
                  AND p.code IN ('iam.roles.manage','iam.role_permissions.manage','iam.role_assignments.manage','iam.access_invitations.read','iam.access_invitations.manage');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_role_structure_1",
                table: "role");

            migrationBuilder.DropIndex(
                name: "ux_account_role_assignment_one_active",
                table: "account_role_assignment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_access_invitation_target_scope_type",
                table: "access_invitation");

            migrationBuilder.AddCheckConstraint(
                name: "ck_role_structure_1",
                table: "role",
                sql: "(owner_scope_type = 'PLATFORM' AND owner_scope_id IS NULL) OR (owner_scope_type IN ('TENANT', 'COMPANY') AND owner_scope_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_access_invitation_target_scope_type",
                table: "access_invitation",
                sql: "target_scope_type IN ('TENANT', 'UNIT', 'COMPANY')");
            migrationBuilder.Sql("""
                INSERT INTO permission_scope (permission_id, scope_type)
                SELECT permission_id, 'COMPANY' FROM permission WHERE service_name = 'IAM'
                  AND code IN ('iam.roles.manage','iam.role_permissions.manage','iam.role_assignments.manage','iam.access_invitations.read','iam.access_invitations.manage')
                ON CONFLICT DO NOTHING;
                INSERT INTO role_permission (role_id, permission_id, granted_at)
                SELECT r.role_id, p.permission_id, CURRENT_TIMESTAMP FROM role r CROSS JOIN permission p
                WHERE r.code = 'BUSINESS_OWNER' AND r.role_type = 'SYSTEM' AND r.owner_scope_type = 'PLATFORM'
                  AND p.service_name = 'IAM' AND p.code IN
                    ('iam.roles.manage','iam.role_permissions.manage','iam.role_assignments.manage','iam.access_invitations.read','iam.access_invitations.manage')
                ON CONFLICT DO NOTHING;
                """);
        }
    }
}
