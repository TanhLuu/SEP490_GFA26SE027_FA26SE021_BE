using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveMembershipContacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MembershipContact");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MembershipContact",
                columns: table => new
                {
                    membership_contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    email = table.Column<string>(type: "varchar(320)", maxLength: 320, nullable: true),
                    full_name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    phone = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true),
                    position_title = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipContact", x => x.membership_contact_id);
                    table.ForeignKey(
                        name: "FK_MembershipContact_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipContact_membership_id",
                table: "MembershipContact",
                column: "membership_id");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipContact_Primary",
                table: "MembershipContact",
                column: "membership_id",
                unique: true,
                filter: "\"is_primary\" = TRUE");
        }
    }
}
