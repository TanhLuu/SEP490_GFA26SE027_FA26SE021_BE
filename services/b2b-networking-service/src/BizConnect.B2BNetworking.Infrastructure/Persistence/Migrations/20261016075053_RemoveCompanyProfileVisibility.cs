using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveCompanyProfileVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Rebuild only derived recommendations, preserving B2B posts and connections.
            migrationBuilder.Sql("""
                DELETE FROM "AiCandidateSync";
                DELETE FROM "NeedRecommendationItem";
                UPDATE "NeedRecommendationSet" SET "DirtySince" = CURRENT_TIMESTAMP,
                    "NextAttemptAt" = NULL, "LockedUntil" = NULL, "Attempts" = 0,
                    "CandidateSetVersion" = NULL, "AiRecommendationRunId" = NULL,
                    "GeneratedAt" = NULL, "LastErrorCode" = NULL, "Version" = "Version" + 1;
                """);

            migrationBuilder.DropColumn(
                name: "ProfileVisibility",
                table: "CompanySearchProjection");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProfileVisibility",
                table: "CompanySearchProjection",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");
        }
    }
}
