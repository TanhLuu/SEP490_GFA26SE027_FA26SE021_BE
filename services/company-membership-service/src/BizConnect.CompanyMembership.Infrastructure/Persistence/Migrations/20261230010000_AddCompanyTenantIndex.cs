using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Migrations;

/// <summary>Adds the shared list of the associations that hold a company's rows. Raw SQL only: the EF model does not
/// change. The association migration <c>IndexCompanyTenants</c> fills it.</summary>
[DbContext(typeof(CompanyMembershipDbContext))]
[Migration("20261230010000_AddCompanyTenantIndex")]
public sealed class AddCompanyTenantIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(CompanyTenants.Index.CreateSql);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(CompanyTenants.Index.DropSql);
}
