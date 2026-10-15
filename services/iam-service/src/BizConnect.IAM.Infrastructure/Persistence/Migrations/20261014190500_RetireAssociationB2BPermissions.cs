using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.IAM.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IAMDbContext))]
[Migration("20261014190500_RetireAssociationB2BPermissions")]
public sealed class RetireAssociationB2BPermissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DELETE FROM role_permission WHERE permission_id IN
            (SELECT permission_id FROM permission WHERE code IN ('B2B_OPPORTUNITY_MANAGE', 'B2B_INTRODUCTION_MANAGE'));
        DELETE FROM permission_scope WHERE permission_id IN
            (SELECT permission_id FROM permission WHERE code IN ('B2B_OPPORTUNITY_MANAGE', 'B2B_INTRODUCTION_MANAGE'));
        DELETE FROM permission WHERE code IN ('B2B_OPPORTUNITY_MANAGE', 'B2B_INTRODUCTION_MANAGE');
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Retired AA permissions must not be restored by rollback.");
}
