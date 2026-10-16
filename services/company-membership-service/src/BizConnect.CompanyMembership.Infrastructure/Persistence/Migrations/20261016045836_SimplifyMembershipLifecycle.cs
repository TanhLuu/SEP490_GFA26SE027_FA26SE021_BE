using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyMembershipLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Preserve every old request, including review metadata, without executing pending decisions.
            migrationBuilder.Sql("""
                INSERT INTO "MembershipHistory" (history_id, membership_id, event_type, changed_by_account_id, occurred_at, reason)
                SELECT r.change_request_id, r.membership_id, 'LEGACY_REQUEST_ARCHIVED', r.requested_by_account_id, r.created_at, to_jsonb(r)::text
                FROM "MembershipChangeRequest" r;
                """);
            migrationBuilder.DropTable(
                name: "MembershipChangeRequest");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MembershipChangeRequest",
                columns: table => new
                {
                    change_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    membership_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    request_type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    requested_by_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    reviewed_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipChangeRequest", x => x.change_request_id);
                    table.CheckConstraint("CK_MembershipChangeRequest_request_type", "\"request_type\" IN ('UPGRADE_PACKAGE', 'DOWNGRADE_PACKAGE', 'LEAVE_ASSOCIATION', 'REACTIVATE')");
                    table.CheckConstraint("CK_MembershipChangeRequest_status", "\"status\" IN ('PENDING', 'APPROVED', 'REJECTED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "FK_MembershipChangeRequest_Membership_membership_id",
                        column: x => x.membership_id,
                        principalTable: "Membership",
                        principalColumn: "membership_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipChangeRequest_membership_id",
                table: "MembershipChangeRequest",
                column: "membership_id");
            migrationBuilder.Sql("""
                INSERT INTO "MembershipChangeRequest"
                SELECT (jsonb_populate_record(NULL::"MembershipChangeRequest", reason::jsonb)).*
                FROM "MembershipHistory" WHERE event_type = 'LEGACY_REQUEST_ARCHIVED';
                DELETE FROM "MembershipHistory" WHERE event_type = 'LEGACY_REQUEST_ARCHIVED';
                """);
        }
    }
}
