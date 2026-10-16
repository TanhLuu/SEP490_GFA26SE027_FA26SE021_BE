using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveCompanyCapabilitiesAndPrimaryIndustry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Recommendations are derived; recompute using the simplified source profile.
            migrationBuilder.Sql("""
                DELETE FROM "AiCandidateSync";
                DELETE FROM "NeedRecommendationItem";
                UPDATE "NeedRecommendationSet" SET "DirtySince" = CURRENT_TIMESTAMP,
                    "NextAttemptAt" = NULL, "LockedUntil" = NULL, "Attempts" = 0,
                    "CandidateSetVersion" = NULL, "AiRecommendationRunId" = NULL,
                    "GeneratedAt" = NULL, "LastErrorCode" = NULL, "Version" = "Version" + 1;
                """);

            migrationBuilder.DropTable(
                name: "CompanyCapabilityProjection");

            migrationBuilder.DropColumn(
                name: "IsPrimary",
                table: "CompanyIndustryProjection");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPrimary",
                table: "CompanyIndustryProjection",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CompanyCapabilityProjection",
                columns: table => new
                {
                    CapabilityId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SourceVersion = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    VisibilityLevel = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyCapabilityProjection", x => x.CapabilityId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyCapabilityProjection_CompanyId",
                table: "CompanyCapabilityProjection",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyCapabilityProjection_Status",
                table: "CompanyCapabilityProjection",
                column: "Status");
        }
    }
}
