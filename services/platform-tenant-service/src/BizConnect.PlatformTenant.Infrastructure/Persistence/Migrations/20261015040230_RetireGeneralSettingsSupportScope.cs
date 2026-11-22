using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;

/// <summary>The retired general settings surface has no support access consumer.</summary>
[DbContext(typeof(PlatformTenantDbContext))]
[Migration("20261015040230_RetireGeneralSettingsSupportScope")]
public sealed class RetireGeneralSettingsSupportScope : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DELETE FROM support_access_grants WHERE scope_code = 'TENANT_SETTINGS_READ';
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Retired general-settings access grants cannot be restored.");
}
