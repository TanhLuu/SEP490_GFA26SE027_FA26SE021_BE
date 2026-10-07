using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCommunityEventCheckIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "attendances",
                columns: table => new
                {
                    attendance_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    checked_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    checked_in_by_account_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_attendances", x => x.attendance_id);
                    table.CheckConstraint("ck_attendance_method", "method IN ('QR','MANUAL','OFFLINE_SYNC')");
                    table.ForeignKey(
                        name: "FK_attendances_event_registrations_registration_id",
                        column: x => x.registration_id,
                        principalTable: "event_registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_attendances_events_event_id",
                        column: x => x.event_id,
                        principalTable: "events",
                        principalColumn: "event_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "checkin_tokens",
                columns: table => new
                {
                    check_in_token_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_checkin_tokens", x => x.check_in_token_id);
                    table.ForeignKey(
                        name: "FK_checkin_tokens_event_registrations_registration_id",
                        column: x => x.registration_id,
                        principalTable: "event_registrations",
                        principalColumn: "registration_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "offline_checkin_operations",
                columns: table => new
                {
                    client_operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_id = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    client_checked_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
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
                name: "IX_attendances_registration_id",
                table: "attendances",
                column: "registration_id");

            migrationBuilder.CreateIndex(
                name: "ux_attendances_event_registration",
                table: "attendances",
                columns: new[] { "event_id", "registration_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_checkin_tokens_registration_id",
                table: "checkin_tokens",
                column: "registration_id");

            migrationBuilder.CreateIndex(
                name: "ux_checkin_tokens_token_hash",
                table: "checkin_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_offline_checkin_operations_event_id",
                table: "offline_checkin_operations",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "IX_offline_checkin_operations_registration_id",
                table: "offline_checkin_operations",
                column: "registration_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attendances");

            migrationBuilder.DropTable(
                name: "checkin_tokens");

            migrationBuilder.DropTable(
                name: "offline_checkin_operations");
        }
    }
}
