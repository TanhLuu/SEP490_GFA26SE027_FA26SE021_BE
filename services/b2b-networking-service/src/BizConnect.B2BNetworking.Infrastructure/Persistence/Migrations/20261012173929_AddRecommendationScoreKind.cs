using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecommendationScoreKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ScoreKind",
                table: "OpportunityRecommendationItem",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "LEXICAL_FTS");

            migrationBuilder.AddColumn<string>(
                name: "ScoreKind",
                table: "NeedRecommendationItem",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "LEXICAL_FTS");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ScoreKind",
                table: "OpportunityRecommendationItem");

            migrationBuilder.DropColumn(
                name: "ScoreKind",
                table: "NeedRecommendationItem");
        }
    }
}
