using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PlatformTenantDbContext))]
[Migration("20261024110000_RemoveSubscriptionEndCancellation")]
public sealed class RemoveSubscriptionEndCancellation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "cancel_at_period_end", table: "tenant_subscriptions");

    // Restores the schema only. Retired future cancellation choices are intentionally not recreated.
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<bool>(name: "cancel_at_period_end", table: "tenant_subscriptions",
            type: "boolean", nullable: false, defaultValue: false);
}
