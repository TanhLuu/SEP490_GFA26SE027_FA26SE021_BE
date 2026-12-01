using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Renewing or changing the platform plan is reserved to the Association Admin; association roles drop it
    /// (it no longer took effect there) so they can still be granted and reinstated.
    /// </summary>
    [DbContext(typeof(IAMDbContext))]
    [Migration("20261201170000_ReserveSubscriptionManagement")]
    public partial class ReserveSubscriptionManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM role_permission rp
                USING role r, permission p
                WHERE rp.role_id = r.role_id AND rp.permission_id = p.permission_id AND r.role_type = 'CUSTOM'
                  AND p.code = 'TENANT_SUBSCRIPTION_MANAGE';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The removed mappings granted nothing; there is nothing to restore.
        }
    }
}
