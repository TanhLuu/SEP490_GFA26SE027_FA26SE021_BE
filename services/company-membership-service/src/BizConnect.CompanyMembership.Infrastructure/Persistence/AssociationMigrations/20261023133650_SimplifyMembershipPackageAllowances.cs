using BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations;

public partial class SimplifyMembershipPackageAllowances : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(MembershipAllowanceSchemaMigration.UpgradeCurrent);
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(MembershipAllowanceSchemaMigration.DowngradeCurrent);
}
