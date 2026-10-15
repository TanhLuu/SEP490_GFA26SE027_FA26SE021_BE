using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    public partial class RemoveStaffLinkInvitations : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM role_permission WHERE permission_id IN
                    (SELECT permission_id FROM permission WHERE code IN ('iam.access_invitations.read', 'iam.access_invitations.manage'));
                DELETE FROM permission_scope WHERE permission_id IN
                    (SELECT permission_id FROM permission WHERE code IN ('iam.access_invitations.read', 'iam.access_invitations.manage'));
                DELETE FROM permission WHERE code IN ('iam.access_invitations.read', 'iam.access_invitations.manage');
                UPDATE account_role_assignment SET grant_source_type = 'MANUAL', grant_source_id = NULL
                    WHERE grant_source_type = 'INVITATION';
                DELETE FROM outbox_message WHERE event_type LIKE 'AccessInvitation%' OR event_type = 'InvitedAccountCreated';
                """);
            migrationBuilder.DropCheckConstraint("ck_account_role_assignment_grant_source_type", "account_role_assignment");
            migrationBuilder.AddCheckConstraint("ck_account_role_assignment_grant_source_type", "account_role_assignment",
                "grant_source_type IN ('BOOTSTRAP', 'MANUAL', 'DOMAIN_EVENT')");
            migrationBuilder.DropTable(name: "access_invitation");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("Retired staff invitations and grants cannot be restored.");
    }
}
