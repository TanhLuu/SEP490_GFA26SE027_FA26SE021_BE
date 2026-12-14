using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropPlanAiModelPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Plans no longer choose AI models: every association uses the shared Chat/Embedding pair of the AI service.
            migrationBuilder.DropColumn(name: "ai_model_policy_json", table: "plan_versions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The dropped per-plan model lists are not restored.
            migrationBuilder.AddColumn<string>(name: "ai_model_policy_json", table: "plan_versions", type: "text", nullable: true);
        }
    }
}
