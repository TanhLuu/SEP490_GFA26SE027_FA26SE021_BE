using BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations;

[DbContext(typeof(CompanyMembershipDbContext))]
[Migration("20261024181000_RemoveInvitationPackage")]
public sealed class RemoveInvitationPackage : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(InvitationPackageSchemaMigration.UpgradeAll);
 protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(InvitationPackageSchemaMigration.DowngradeAll);
}
