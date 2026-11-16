using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PlatformTenantDbContext))]
[Migration("20261010130000_PreserveExistingGroupedPackageAccess")]
public sealed class PreserveExistingGroupedPackageAccess : Migration
{
    // These modules were not package-gated previously. Preserve that implicit access
    // on historical versions; only newly saved versions select the new optional groups.
    internal static string BackfillSql => BizConnect.PlatformTenant.Infrastructure.Persistence.Seeding.PlatformTenantSeed.LegacyGroupedPlanBackfillSql;
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(BackfillSql);
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Removing historical module access is not a safe downgrade.");
}
