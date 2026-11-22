using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLegacyRenewalProjectionFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "membership_ends_at",
                table: "EngagementRiskProjection");

            migrationBuilder.DropColumn(
                name: "renewed",
                table: "EngagementRiskProjection");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "membership_ends_at",
                table: "EngagementRiskProjection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "renewed",
                table: "EngagementRiskProjection",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
