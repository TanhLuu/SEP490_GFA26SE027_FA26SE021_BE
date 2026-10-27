using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConstrainNarrativeRationaleSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_engagement_narrative_rationale_source",
                table: "EngagementNarrativeJob",
                sql: "rationale_source IS NULL OR rationale_source IN ('AI','RULES')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_engagement_narrative_rationale_source",
                table: "EngagementNarrativeJob");
        }
    }
}
