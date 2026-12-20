using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Voting, answering a survey and registering for an event are acts of the member company (its BUSINESS_OWNER), never
    /// of association staff, so COMMUNITY_VOTING_CAST, COMMUNITY_SURVEY_RESPOND and COMMUNITY_EVENT_REGISTER granted nothing
    /// and are no longer in the catalog. Their grants go first (system and custom roles alike), then the permissions:
    /// otherwise the authorization seeder finds system roles holding permissions outside the catalog and stops IAM. Custom
    /// roles that lose a grant get a new version so an editor holding the old one reloads instead of overwriting.
    /// Down is empty: the rows are not restored, and an older release re-adds its catalog on start.
    /// </summary>
    [DbContext(typeof(IAMDbContext))]
    [Migration("20261220090000_RemoveMemberActionPermissions")]
    public partial class RemoveMemberActionPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE role SET version = version + 1, updated_at = now()
                WHERE role_type = 'CUSTOM' AND role_id IN (
                    SELECT rp.role_id FROM role_permission rp JOIN permission p ON p.permission_id = rp.permission_id
                    WHERE p.code IN ('COMMUNITY_VOTING_CAST', 'COMMUNITY_SURVEY_RESPOND', 'COMMUNITY_EVENT_REGISTER'));
                DELETE FROM role_permission WHERE permission_id IN (
                    SELECT permission_id FROM permission WHERE code IN ('COMMUNITY_VOTING_CAST', 'COMMUNITY_SURVEY_RESPOND', 'COMMUNITY_EVENT_REGISTER'));
                DELETE FROM permission_scope WHERE permission_id IN (
                    SELECT permission_id FROM permission WHERE code IN ('COMMUNITY_VOTING_CAST', 'COMMUNITY_SURVEY_RESPOND', 'COMMUNITY_EVENT_REGISTER'));
                DELETE FROM permission WHERE code IN ('COMMUNITY_VOTING_CAST', 'COMMUNITY_SURVEY_RESPOND', 'COMMUNITY_EVENT_REGISTER');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
