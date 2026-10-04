using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMembershipInvitationApplicationLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "invitation_id",
                table: "MembershipApplication",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipContact_Primary",
                table: "MembershipContact",
                column: "membership_id",
                unique: true,
                filter: "\"is_primary\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipApplication_invitation_id",
                table: "MembershipApplication",
                column: "invitation_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MembershipApplication_MembershipInvitation_invitation_id",
                table: "MembershipApplication",
                column: "invitation_id",
                principalTable: "MembershipInvitation",
                principalColumn: "invitation_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MembershipApplication_MembershipInvitation_invitation_id",
                table: "MembershipApplication");

            migrationBuilder.DropIndex(
                name: "IX_MembershipContact_Primary",
                table: "MembershipContact");

            migrationBuilder.DropIndex(
                name: "IX_MembershipApplication_invitation_id",
                table: "MembershipApplication");

            migrationBuilder.DropColumn(
                name: "invitation_id",
                table: "MembershipApplication");
        }
    }
}
