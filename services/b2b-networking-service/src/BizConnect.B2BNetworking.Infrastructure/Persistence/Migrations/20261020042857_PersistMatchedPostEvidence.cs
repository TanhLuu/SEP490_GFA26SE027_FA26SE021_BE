using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PersistMatchedPostEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MatchedPostId",
                table: "NeedRecommendationItem",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "MatchedPostVersion",
                table: "NeedRecommendationItem",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_NeedRecommendationItem_MatchedPost",
                table: "NeedRecommendationItem",
                sql: "(\"MatchedPostId\" IS NULL AND \"MatchedPostVersion\" IS NULL) OR (\"MatchedPostId\" IS NOT NULL AND \"MatchedPostVersion\" IS NOT NULL AND \"MatchedPostVersion\" >= 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_NeedRecommendationItem_MatchedPost",
                table: "NeedRecommendationItem");

            migrationBuilder.DropColumn(
                name: "MatchedPostId",
                table: "NeedRecommendationItem");

            migrationBuilder.DropColumn(
                name: "MatchedPostVersion",
                table: "NeedRecommendationItem");
        }
    }
}
