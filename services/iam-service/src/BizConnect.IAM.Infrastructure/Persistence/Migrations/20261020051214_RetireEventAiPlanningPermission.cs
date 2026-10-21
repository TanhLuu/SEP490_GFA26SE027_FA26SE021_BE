using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RetireEventAiPlanningPermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM role_permission WHERE permission_id IN
                    (SELECT permission_id FROM permission WHERE code = 'COMMUNITY_EVENT_AI_PLAN');
                DELETE FROM permission_scope WHERE permission_id IN
                    (SELECT permission_id FROM permission WHERE code = 'COMMUNITY_EVENT_AI_PLAN');
                DELETE FROM permission WHERE code = 'COMMUNITY_EVENT_AI_PLAN';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Restore the reviewed backup to recover original grants of the retired feature.");
        }
    }
}
