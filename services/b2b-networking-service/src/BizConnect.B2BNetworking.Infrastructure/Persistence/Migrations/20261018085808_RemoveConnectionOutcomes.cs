using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveConnectionOutcomes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Retired events must not be delivered after their feature has been removed.
            migrationBuilder.Sql("""
                DELETE FROM "OutboxMessage"
                WHERE "EventType" IN (
                    'BizConnect.B2BNetworking.ConnectionOutcomeReported.v1',
                    'BizConnect.B2BNetworking.OutcomeConfirmationRecorded.v1');
                """);

            migrationBuilder.DropTable(
                name: "OutcomeConfirmation");

            migrationBuilder.DropTable(
                name: "ConnectionOutcome");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConnectionOutcome",
                columns: table => new
                {
                    ConnectionOutcomeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    OutcomeType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ReportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReportedByCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Summary = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectionOutcome", x => x.ConnectionOutcomeId);
                    table.ForeignKey(
                        name: "FK_ConnectionOutcome_Connection_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "Connection",
                        principalColumn: "ConnectionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OutcomeConfirmation",
                columns: table => new
                {
                    OutcomeConfirmationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Comment = table.Column<string>(type: "text", nullable: true),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConnectionOutcomeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutcomeConfirmation", x => x.OutcomeConfirmationId);
                    table.ForeignKey(
                        name: "FK_OutcomeConfirmation_ConnectionOutcome_ConnectionOutcomeId",
                        column: x => x.ConnectionOutcomeId,
                        principalTable: "ConnectionOutcome",
                        principalColumn: "ConnectionOutcomeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionOutcome_ConnectionId",
                table: "ConnectionOutcome",
                column: "ConnectionId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeConfirmation_ConnectionOutcomeId_CompanyId",
                table: "OutcomeConfirmation",
                columns: new[] { "ConnectionOutcomeId", "CompanyId" },
                unique: true);
        }
    }
}
