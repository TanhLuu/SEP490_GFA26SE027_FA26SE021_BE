using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTradeOpportunities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SavedOpportunity",
                columns: table => new
                {
                    SavedOpportunityId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ObjectType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ObjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    SavedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedOpportunity", x => x.SavedOpportunityId);
                });

            migrationBuilder.CreateTable(
                name: "TradeOpportunity",
                columns: table => new
                {
                    TradeOpportunityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedByAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    SourceType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ExternalPartyName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    Visibility = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeOpportunity", x => x.TradeOpportunityId);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityInvitation",
                columns: table => new
                {
                    OpportunityInvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                    TradeOpportunityId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvitedByAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    InvitedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RespondedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityInvitation", x => x.OpportunityInvitationId);
                    table.ForeignKey(
                        name: "FK_OpportunityInvitation_TradeOpportunity_TradeOpportunityId",
                        column: x => x.TradeOpportunityId,
                        principalTable: "TradeOpportunity",
                        principalColumn: "TradeOpportunityId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TradeOpportunityRequirement",
                columns: table => new
                {
                    RequirementId = table.Column<Guid>(type: "uuid", nullable: false),
                    TradeOpportunityId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequirementType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RequirementText = table.Column<string>(type: "text", nullable: false),
                    IsMandatory = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeOpportunityRequirement", x => x.RequirementId);
                    table.ForeignKey(
                        name: "FK_TradeOpportunityRequirement_TradeOpportunity_TradeOpportuni~",
                        column: x => x.TradeOpportunityId,
                        principalTable: "TradeOpportunity",
                        principalColumn: "TradeOpportunityId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityInvitation_TradeOpportunityId_CompanyId",
                table: "OpportunityInvitation",
                columns: new[] { "TradeOpportunityId", "CompanyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavedOpportunity_AccountId_CompanyId_ObjectType_ObjectId",
                table: "SavedOpportunity",
                columns: new[] { "AccountId", "CompanyId", "ObjectType", "ObjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TradeOpportunityRequirement_TradeOpportunityId",
                table: "TradeOpportunityRequirement",
                column: "TradeOpportunityId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OpportunityInvitation");

            migrationBuilder.DropTable(
                name: "SavedOpportunity");

            migrationBuilder.DropTable(
                name: "TradeOpportunityRequirement");

            migrationBuilder.DropTable(
                name: "TradeOpportunity");
        }
    }
}
