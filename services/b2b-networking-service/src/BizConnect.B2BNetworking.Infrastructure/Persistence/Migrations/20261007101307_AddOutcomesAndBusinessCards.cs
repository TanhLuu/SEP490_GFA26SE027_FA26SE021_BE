using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOutcomesAndBusinessCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BusinessCard",
                columns: table => new
                {
                    BusinessCardId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    PositionTitle = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    QrTokenHash = table.Column<byte[]>(type: "bytea", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessCard", x => x.BusinessCardId);
                });

            migrationBuilder.CreateTable(
                name: "ConnectionOutcome",
                columns: table => new
                {
                    ConnectionOutcomeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportedByCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    OutcomeType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Summary = table.Column<string>(type: "text", nullable: true),
                    ReportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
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
                    ConnectionOutcomeId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Comment = table.Column<string>(type: "text", nullable: true),
                    ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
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
                name: "IX_BusinessCard_QrTokenHash",
                table: "BusinessCard",
                column: "QrTokenHash",
                unique: true);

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessCard");

            migrationBuilder.DropTable(
                name: "OutcomeConfirmation");

            migrationBuilder.DropTable(
                name: "ConnectionOutcome");
        }
    }
}
