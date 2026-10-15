using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Migrations
{
    public partial class BooleanFeaturePreferencesAndBillingPeriods : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Preserve existing feature toggles; discard only the retired arbitrary key/value settings.
            migrationBuilder.Sql("""
                DELETE FROM tenant_settings
                WHERE value_type <> 'BOOLEAN' OR setting_key !~ '^feature\.[A-Z][A-Z0-9_]*\.enabled$';
                ALTER TABLE tenant_settings RENAME COLUMN setting_value TO is_enabled;
                ALTER TABLE tenant_settings ALTER COLUMN is_enabled TYPE boolean
                    USING (lower(btrim(is_enabled)) = 'true');
                """);
            migrationBuilder.DropColumn(name: "value_type", table: "tenant_settings");
            migrationBuilder.AddCheckConstraint(name: "ck_tenant_settings_feature_key", table: "tenant_settings",
                sql: @"setting_key ~ '^feature\.[A-Z][A-Z0-9_]*\.enabled$'");
            // Existing paid terms must be reconciled explicitly, never silently repriced or shortened.
            migrationBuilder.AddCheckConstraint(name: "ck_plan_versions_billing_period", table: "plan_versions",
                sql: "billing_period IN ('MONTHLY', 'YEARLY')");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("Retired arbitrary settings cannot be restored.");
    }
}
