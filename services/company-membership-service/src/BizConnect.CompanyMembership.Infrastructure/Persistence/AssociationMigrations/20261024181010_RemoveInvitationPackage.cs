using BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations;

[DbContext(typeof(CompanyMembershipAssociationDbContext))]
[Migration("20261024181010_RemoveInvitationPackage")]
public sealed class RemoveInvitationPackage : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(InvitationPackageSchemaMigration.UpgradeCurrent);
 protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(InvitationPackageSchemaMigration.DowngradeCurrent);
}
