using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUnusedMembershipHistoryPackage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Refuse to discard unexpected history on other installations.
            migrationBuilder.Sql("""
                LOCK TABLE "MembershipHistory" IN ACCESS EXCLUSIVE MODE;
                DO $cleanup$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "MembershipHistory" WHERE from_package_id IS NOT NULL) THEN
                        RAISE EXCEPTION 'Cleanup stopped: retired storage contains data requiring explicit review and archival';
                    END IF;
                END $cleanup$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_MembershipHistory_MembershipPackage_from_package_id",
                table: "MembershipHistory");

            migrationBuilder.DropIndex(
                name: "IX_MembershipHistory_from_package_id",
                table: "MembershipHistory");

            migrationBuilder.DropColumn(
                name: "from_package_id",
                table: "MembershipHistory");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "from_package_id",
                table: "MembershipHistory",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipHistory_from_package_id",
                table: "MembershipHistory",
                column: "from_package_id");

            migrationBuilder.AddForeignKey(
                name: "FK_MembershipHistory_MembershipPackage_from_package_id",
                table: "MembershipHistory",
                column: "from_package_id",
                principalTable: "MembershipPackage",
                principalColumn: "package_id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
