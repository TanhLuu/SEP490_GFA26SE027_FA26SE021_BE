using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The alert threshold is the one chosen by training and shipped with the model; the Super Admin no longer sets it.
    /// Down restores an empty column (the suggested threshold).
    /// </summary>
    public partial class DropEngagementThreshold : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "ck_engagement_schedule_threshold", table: "engagement_schedule_settings");
            migrationBuilder.DropColumn(name: "threshold", table: "engagement_schedule_settings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "threshold", table: "engagement_schedule_settings",
                type: "numeric(3,2)", precision: 3, scale: 2, nullable: true);
            migrationBuilder.AddCheckConstraint(name: "ck_engagement_schedule_threshold", table: "engagement_schedule_settings",
                sql: "threshold BETWEEN 0.05 AND 0.95");
        }
    }
}
