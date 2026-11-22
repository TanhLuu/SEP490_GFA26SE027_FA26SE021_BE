using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveOrganizationUnitAudience : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_survey_audience",
                table: "survey_audiences");

            migrationBuilder.DropCheckConstraint(
                name: "ck_article_audiences_type",
                table: "article_audiences");

            migrationBuilder.AddCheckConstraint(
                name: "ck_survey_audience",
                table: "survey_audiences",
                sql: "(audience_type = 'ALL_MEMBERS' AND audience_id IS NULL) OR (audience_type IN ('MEMBERSHIP_PACKAGE', 'COMPANY') AND audience_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_article_audiences_type",
                table: "article_audiences",
                sql: "audience_type IN ('MEMBERSHIP_PACKAGE', 'COMPANY', 'ACCOUNT')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_survey_audience",
                table: "survey_audiences");

            migrationBuilder.DropCheckConstraint(
                name: "ck_article_audiences_type",
                table: "article_audiences");

            migrationBuilder.AddCheckConstraint(
                name: "ck_survey_audience",
                table: "survey_audiences",
                sql: "(audience_type = 'ALL_MEMBERS' AND audience_id IS NULL) OR (audience_type IN ('MEMBERSHIP_PACKAGE', 'ORGANIZATION_UNIT', 'COMPANY') AND audience_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_article_audiences_type",
                table: "article_audiences",
                sql: "audience_type IN ('MEMBERSHIP_PACKAGE', 'ORGANIZATION_UNIT', 'COMPANY', 'ACCOUNT')");
        }
    }
}
