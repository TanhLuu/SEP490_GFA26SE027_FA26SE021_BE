using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.AssociationMigrations;

/// <summary>Lists this association in <c>public.membership_company_tenants</c> for every company it has rows of, now
/// and for each row added later.</summary>
[DbContext(typeof(CompanyMembershipAssociationDbContext))]
[Migration("20261230010010_IndexCompanyTenants")]
public sealed class IndexCompanyTenants : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(CompanyTenants.Index.AttachSql(CompanyTenants.Tables));

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(CompanyTenants.Index.DetachSql(CompanyTenants.Tables));
}
