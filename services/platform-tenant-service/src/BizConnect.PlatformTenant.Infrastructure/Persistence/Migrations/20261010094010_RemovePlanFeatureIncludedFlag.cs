using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemovePlanFeatureIncludedFlag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("LOCK TABLE plan_version_features IN ACCESS EXCLUSIVE MODE;");
            // An excluded mapping becomes absence, never a newly granted capability.
            migrationBuilder.Sql("DELETE FROM plan_version_features WHERE is_enabled = FALSE;");
            migrationBuilder.DropColumn(
                name: "is_enabled",
                table: "plan_version_features");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_enabled",
                table: "plan_version_features",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }
    }
}
