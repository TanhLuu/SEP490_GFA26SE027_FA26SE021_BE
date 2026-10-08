using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIntroductionsAndConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BusinessIntroduction",
                columns: table => new
                {
                    IntroductionId = table.Column<Guid>(type: "uuid", nullable: false),
                    IntroducerType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IntroducerId = table.Column<Guid>(type: "uuid", nullable: true),
                    FromCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessNeedId = table.Column<Guid>(type: "uuid", nullable: true),
                    TradeOpportunityId = table.Column<Guid>(type: "uuid", nullable: true),
                    Message = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessIntroduction", x => x.IntroductionId);
                    table.ForeignKey(
                        name: "FK_BusinessIntroduction_BusinessNeed_BusinessNeedId",
                        column: x => x.BusinessNeedId,
                        principalTable: "BusinessNeed",
                        principalColumn: "BusinessNeedId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessIntroduction_TradeOpportunity_TradeOpportunityId",
                        column: x => x.TradeOpportunityId,
                        principalTable: "TradeOpportunity",
                        principalColumn: "TradeOpportunityId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Connection",
                columns: table => new
                {
                    ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyAId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyBId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedByCompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConnectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Connection", x => x.ConnectionId);
                });

            migrationBuilder.CreateTable(
                name: "ConnectionContext",
                columns: table => new
                {
                    ConnectionContextId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourceType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SourceRefId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectionContext", x => x.ConnectionContextId);
                    table.ForeignKey(
                        name: "FK_ConnectionContext_Connection_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "Connection",
                        principalColumn: "ConnectionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConnectionHistory",
                columns: table => new
                {
                    ConnectionHistoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ToStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ChangedByAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "text", nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectionHistory", x => x.ConnectionHistoryId);
                    table.ForeignKey(
                        name: "FK_ConnectionHistory_Connection_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "Connection",
                        principalColumn: "ConnectionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessIntroduction_BusinessNeedId",
                table: "BusinessIntroduction",
                column: "BusinessNeedId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessIntroduction_TradeOpportunityId",
                table: "BusinessIntroduction",
                column: "TradeOpportunityId");

            migrationBuilder.CreateIndex(
                name: "IX_Connection_CompanyAId_CompanyBId",
                table: "Connection",
                columns: new[] { "CompanyAId", "CompanyBId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Connection_Status",
                table: "Connection",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionContext_ConnectionId",
                table: "ConnectionContext",
                column: "ConnectionId");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionHistory_ConnectionId_OccurredAt",
                table: "ConnectionHistory",
                columns: new[] { "ConnectionId", "OccurredAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessIntroduction");

            migrationBuilder.DropTable(
                name: "ConnectionContext");

            migrationBuilder.DropTable(
                name: "ConnectionHistory");

            migrationBuilder.DropTable(
                name: "Connection");
        }
    }
}
