using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnitScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM permission_scope WHERE scope_type = 'UNIT';");

            migrationBuilder.DropCheckConstraint(
                name: "ck_permission_scope_scope_type",
                table: "permission_scope");

            migrationBuilder.DropCheckConstraint(
                name: "ck_account_role_assignment_structure_1",
                table: "account_role_assignment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_account_role_assignment_target_scope_type",
                table: "account_role_assignment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_access_invitation_target_scope_type",
                table: "access_invitation");

            migrationBuilder.AddCheckConstraint(
                name: "ck_permission_scope_scope_type",
                table: "permission_scope",
                sql: "scope_type IN ('PLATFORM', 'TENANT', 'COMPANY')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_role_assignment_structure_1",
                table: "account_role_assignment",
                sql: "(target_scope_type = 'PLATFORM' AND target_scope_id IS NULL) OR (target_scope_type IN ('TENANT', 'COMPANY') AND target_scope_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_role_assignment_target_scope_type",
                table: "account_role_assignment",
                sql: "target_scope_type IN ('PLATFORM', 'TENANT', 'COMPANY')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_access_invitation_target_scope_type",
                table: "access_invitation",
                sql: "target_scope_type IN ('TENANT')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_permission_scope_scope_type",
                table: "permission_scope");

            migrationBuilder.DropCheckConstraint(
                name: "ck_account_role_assignment_structure_1",
                table: "account_role_assignment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_account_role_assignment_target_scope_type",
                table: "account_role_assignment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_access_invitation_target_scope_type",
                table: "access_invitation");

            migrationBuilder.AddCheckConstraint(
                name: "ck_permission_scope_scope_type",
                table: "permission_scope",
                sql: "scope_type IN ('PLATFORM', 'TENANT', 'UNIT', 'COMPANY')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_role_assignment_structure_1",
                table: "account_role_assignment",
                sql: "(target_scope_type = 'PLATFORM' AND target_scope_id IS NULL) OR (target_scope_type IN ('TENANT', 'UNIT', 'COMPANY') AND target_scope_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_account_role_assignment_target_scope_type",
                table: "account_role_assignment",
                sql: "target_scope_type IN ('PLATFORM', 'TENANT', 'UNIT', 'COMPANY')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_access_invitation_target_scope_type",
                table: "access_invitation",
                sql: "target_scope_type IN ('TENANT', 'UNIT')");
        }
    }
}
