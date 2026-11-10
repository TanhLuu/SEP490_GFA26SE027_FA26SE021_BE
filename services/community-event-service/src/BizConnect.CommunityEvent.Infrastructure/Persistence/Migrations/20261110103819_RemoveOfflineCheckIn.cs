using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveOfflineCheckIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "offline_checkin_operations");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "offline_checkin_operations",
                columns: table => new
                {
                    client_operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_checked_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    device_id = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    result = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_offline_checkin_operations", x => x.client_operation_id);
                    table.CheckConstraint("ck_offline_checkin_result", "result IN ('ACCEPTED','DUPLICATE','REJECTED')");
                    table.ForeignKey(
                        name: "FK_offline_checkin_operations_event_registrations_registration~",
                        column: x => x.registration_id,
                        principalTable: "event_registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_offline_checkin_operations_events_event_id",
                        column: x => x.event_id,
                        principalTable: "events",
                        principalColumn: "event_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_offline_checkin_operations_event_id",
                table: "offline_checkin_operations",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "IX_offline_checkin_operations_registration_id",
                table: "offline_checkin_operations",
                column: "registration_id");
        }
    }
}
