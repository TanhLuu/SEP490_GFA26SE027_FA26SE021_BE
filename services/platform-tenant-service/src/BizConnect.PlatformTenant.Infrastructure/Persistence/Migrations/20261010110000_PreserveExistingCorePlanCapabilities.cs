using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PlatformTenantDbContext))]
[Migration("20261010110000_PreserveExistingCorePlanCapabilities")]
public sealed class PreserveExistingCorePlanCapabilities : Migration
{
    // Data-only: existing subscriptions previously had implicit membership/event creation rights.
    // Make those rights explicit before quota policies begin checking the corresponding capability.
    internal static string BackfillSql => BizConnect.PlatformTenant.Infrastructure.Persistence.Seeding.PlatformTenantSeed.LegacyCorePlanBackfillSql;

    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(BackfillSql);

    // Removing a purchased capability on downgrade would revoke historical rights.
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("This rights-preserving data migration cannot be reversed safely.");
}
